using System.Globalization;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Roles;

/// <summary>Retains the public specialist grants and their exact internal native versions within the current governance transaction.</summary>
internal sealed record RolePermissionTarget(RolePermissionReview Review, GovernanceVersions Versions, string ETag)
{
    /// <summary>Reads canonical native roles, the complete stored grants and the separate command revision under governance ownership.</summary>
    internal static async Task<RolePermissionTarget> ReadAsync(PlatformDbContext db, string id, DateTimeOffset expires, CancellationToken token)
    {
        var grants = new GovernanceGrants(db);
        var roles = await grants.ReadRolesAsync(token);
        var role = roles.SingleOrDefault(candidate => candidate.Id == id);
        if (role?.Name is not { } name || !RolePermissionRules.IsSpecialist(name))
        {
            throw new RolePermissionMissing();
        }
        var revision = await db.Set<AdministratorGovernance>().AsNoTracking().Where(row => row.Id == GovernanceLimits.Singleton)
            .Select(row => row.AuthorityRevision).SingleAsync(token);
        if (!GovernanceRequest.IsIdentifier(role.ConcurrencyStamp) || revision is < 0 or long.MaxValue)
        {
            throw new FactorUnavailableException();
        }
        var allowed = AdministratorPermissions.Bundles[name];
        var current = await grants.ReadClaimsAsync(role, token);
        var review = new RolePermissionReview(id, name, allowed.Order(StringComparer.Ordinal).ToArray(), current.Order(StringComparer.Ordinal).ToArray(), expires);
        if (!review.IsValid(id))
        {
            throw new FactorUnavailableException();
        }
        var version = UserProfileVersion.Create(id, string.Concat(role.ConcurrencyStamp, '\0', revision.ToString(CultureInfo.InvariantCulture)));
        return new(review, new(revision, RoleStamp: role.ConcurrencyStamp), version);
    }

    /// <summary>Accepts only the original resource version and a real transition from its current exact grant set.</summary>
    internal GovernanceRequest Select(RolePermissionPreparation input)
    {
        if (input.Version != ETag)
        {
            throw new RolePermissionStale();
        }
        if (!Review.Allowed.Contains(input.Change.Permission, StringComparer.Ordinal))
        {
            throw new RolePermissionInvalid();
        }
        if (input.Change.Add == Review.Granted.Contains(input.Change.Permission, StringComparer.Ordinal))
        {
            throw new RolePermissionConflict();
        }
        var action = input.Change.Add ? GovernanceAction.AddGrant : GovernanceAction.RemoveGrant;
        return GovernanceRequest.Create(action, Versions, roleId: Review.RoleId, permission: input.Change.Permission) ?? throw new FactorUnavailableException();
    }
}

/// <summary>Binds the parsed finite change to its exact canonical resource and original strong tag.</summary>
internal sealed record RolePermissionPreparation(string RoleId, RolePermissionChange Change, string Version);

/// <summary>Indicates that no editable specialist role has this exact identity.</summary>
internal sealed class RolePermissionMissing : Exception;

/// <summary>Indicates that this exact role or the governance authority changed since review.</summary>
internal sealed class RolePermissionStale : Exception;

/// <summary>Indicates a choice outside the selected specialist's finite bundle.</summary>
internal sealed class RolePermissionInvalid : Exception;

/// <summary>Indicates that the selected grant already has the requested state.</summary>
internal sealed class RolePermissionConflict : Exception;
