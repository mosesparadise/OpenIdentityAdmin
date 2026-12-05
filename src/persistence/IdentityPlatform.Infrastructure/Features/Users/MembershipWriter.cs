using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Adds one custom role using the owned native Identity manager and verifies the exact resulting membership.</summary>
internal static class MembershipWriter
{
    private const string User = "User", Role = "Role", Assigned = "UserRoleAssigned", AssignedRole = "AssignedToUser";

    /// <summary>Conditions the addition on the original target version and commits both audit targets in the same caller-owned transaction.</summary>
    internal static ValueTask<MembershipView> StageAsync(ProtocolStorageScope scope, MembershipIntent intent, string actor, Guid correlation,
        DateTimeOffset deadline, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var database = (PlatformDbContext)scope.Owner.Database;
        using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(database, current);
        var before = await MembershipTarget.ReadAsync(database, actor, intent.UserId, deadline, current);
        if (before.Version != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        var role = await SelectAsync(database, manager, intent.Assignment.RoleId, current);
        if (before.Details.Roles.Count >= GovernanceLimits.Memberships || before.Details.Roles.Any(row => row.Id == role.Id))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await AddAsync(database, manager, intent.UserId, role, current);
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        await IdentityChangeAudit.SaveAsync(database, actor, intent.UserId, User, Assigned, correlation, now, current);
        await IdentityChangeAudit.SaveAsync(database, actor, role.Id, Role, AssignedRole, correlation, now, current);
        var after = await MembershipTarget.ReadAsync(database, actor, intent.UserId, deadline, current);
        var expected = before.Details.Roles.Append(new AssignedRole(role.Id, role.Name!)).OrderBy(row => row.Id, StringComparer.Ordinal);
        if (after.Version == before.Version || !after.Details.Roles.SequenceEqual(expected))
        {
            throw new InvalidDataException();
        }
        return after;
    }, token, write: true);

    /// <summary>Confirms native Identity rotated both stamps and preserved every other scalar on the account.</summary>
    private static async Task AddAsync(PlatformDbContext database, UserProfileManager manager, string id, IdentityRole role, CancellationToken token)
    {
        var user = await manager.FindByIdAsync(id);
        if (user is null || user.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var original = database.Entry(user).CurrentValues.Clone();
        UserProfileWriter.RequireSuccess(await manager.AddToRoleAsync(user, role.Name!), manager.ErrorDescriber, UserProfileFailure.Conflict);
        UserProfileWriter.RequireSuccess(await manager.UpdateSecurityStampAsync(user), manager.ErrorDescriber, UserProfileFailure.Conflict);
        var saved = await database.Users.AsNoTracking().SingleAsync(row => row.Id == id, token);
        var values = database.Entry(saved).CurrentValues;
        foreach (var field in original.Properties)
        {
            if (field.Name is nameof(PlatformUser.SecurityStamp) or nameof(PlatformUser.ConcurrencyStamp))
            {
                if (string.IsNullOrEmpty(values[field] as string) || Equals(original[field], values[field]))
                {
                    throw new InvalidDataException();
                }
            }
            else if (!Equals(original[field], values[field]))
            {
                throw new InvalidDataException();
            }
        }
    }

    /// <summary>Resolves an exact custom ID to the unique normalized name that native Identity will use and validates persisted claims.</summary>
    private static async Task<IdentityRole> SelectAsync(PlatformDbContext database, UserProfileManager manager, string id, CancellationToken token)
    {
        var grants = new GovernanceGrants(database);
        var catalogue = await grants.ReadRolesAsync(token);
        var role = catalogue.SingleOrDefault(row => row.Id == id) ?? throw new UserProfileRejected(UserProfileFailure.Missing);
        if (!RoleDirectoryRules.IsValid(new RoleSummary(role.Id, role.Name!, false)) || role.NormalizedName != manager.NormalizeName(role.Name) ||
            catalogue.Any(other => other.Id != id && other.NormalizedName == role.NormalizedName))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await grants.ReadClaimsAsync(role, token);
        return role;
    }
}
