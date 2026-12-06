using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Reads one ordinary user's complete custom-role membership under the authoritative governance lock.</summary>
internal static class MembershipTarget
{
    private const string VersionDomain = "user-membership-v1";

    /// <summary>Rejects protected identities and returns an exact bounded snapshot with a membership-specific strong validator.</summary>
    internal static async Task<MembershipView> ReadAsync(PlatformDbContext database, string actor, string id, DateTimeOffset expires, CancellationToken token)
    {
        await UserProfileTarget.RequireOrdinaryAsync(database, actor, id, token);
        if (await database.Set<PilotManifest>().AnyAsync(row => row.UserId == id, token))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        var user = await database.Users.AsNoTracking().Where(row => row.Id == id).Select(row => new { row.Id, row.ConcurrencyStamp }).SingleOrDefaultAsync(token);
        if (user is null || user.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var links = await database.UserRoles.AsNoTracking().Where(row => row.UserId == id)
            .OrderBy(row => row.RoleId).Take(GovernanceLimits.Memberships + 1).ToListAsync(token);
        if (links.Count > GovernanceLimits.Memberships || links.Any(row => row.UserId != id))
        {
            throw new InvalidDataException();
        }
        var catalogue = (await new GovernanceGrants(database).ReadRolesAsync(token)).ToDictionary(role => role.Id, StringComparer.Ordinal);
        var roles = links.OrderBy(link => link.RoleId, StringComparer.Ordinal).Select(link => catalogue.TryGetValue(link.RoleId, out var role) ?
            new AssignedRole(role.Id, role.Name!) : throw new InvalidDataException()).ToArray();
        var details = new UserRoleMemberships(id, roles, expires);
        if (!details.IsValid(id) || string.IsNullOrEmpty(user.ConcurrencyStamp))
        {
            throw new InvalidDataException();
        }
        await RequireCustomClaimsAsync(database, roles.Select(role => role.Id).ToArray(), token);
        var version = UserProfileVersion.Create(VersionDomain, JsonSerializer.Serialize(new
        {
            id,
            user.ConcurrencyStamp,
            roles
        }));
        return new(details, version);
    }

    /// <summary>Rejects unbounded memberships and any permission-bearing role for an ordinary account action.</summary>
    internal static async Task RequireOrdinaryClaimsAsync(PlatformDbContext database, string id, CancellationToken token)
    {
        var links = await database.UserRoles.AsNoTracking().Where(row => row.UserId == id).Take(GovernanceLimits.Memberships + 1).ToArrayAsync(token);
        if (links.Length > GovernanceLimits.Memberships || links.Any(row => row.UserId != id))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await RequireCustomClaimsAsync(database, links.Select(row => row.RoleId).ToArray(), token, rejectPrivileged: true);
    }

    /// <summary>Validates the bounded claim types on all assigned roles in a single projection without loading claim values.</summary>
    private static async Task RequireCustomClaimsAsync(PlatformDbContext database, string[] ids, CancellationToken token, bool rejectPrivileged = false)
    {
        if (ids.Length == 0)
        {
            return;
        }
        var claims = await database.RoleClaims.AsNoTracking().Where(row => ids.Contains(row.RoleId)).OrderBy(row => row.Id)
            .Select(row => new { row.RoleId, row.ClaimType }).Take(ids.Length * GovernanceLimits.Claims + 1).ToListAsync(token);
        var privileged = claims.Any(row => string.Equals(row.ClaimType?.Trim(), AdministratorPermissions.ClaimType, StringComparison.OrdinalIgnoreCase));
        if (rejectPrivileged && privileged)
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        if (privileged || claims.Any(row => !ids.Contains(row.RoleId, StringComparer.Ordinal)) ||
            claims.GroupBy(row => row.RoleId, StringComparer.Ordinal).Any(group => group.Count() > GovernanceLimits.Claims))
        {
            throw new InvalidDataException();
        }
    }

}

/// <summary>Pairs safe membership details with their distinct transport validator.</summary>
internal sealed record MembershipView(UserRoleMemberships Details, string Version);

/// <summary>Binds a selected role to one subject and exact membership observation.</summary>
internal sealed record MembershipIntent(string UserId, RoleAssignment Assignment, string Version, bool Remove);
