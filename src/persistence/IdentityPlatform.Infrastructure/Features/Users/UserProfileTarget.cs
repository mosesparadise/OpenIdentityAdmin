using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Rejects subjects already governed by administrator enrollment, bootstrap or membership under the governance lock.</summary>
internal static class UserProfileTarget
{
    /// <summary>Checks the actor and persisted target restrictions even for disabled users and incomplete enrollments.</summary>
    internal static async Task RequireOrdinaryAsync(PlatformDbContext database, string actor, string target, CancellationToken token)
    {
        if (await ClosedAccountSubject.ExistsAsync(database, target, token))
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        await RequireUnprotectedAsync(database, actor, target, token);
    }

    /// <summary>Checks immutable account protections independently of a retained deletion job.</summary>
    internal static async Task RequireUnprotectedAsync(PlatformDbContext database, string actor, string target, CancellationToken token)
    {
        if (target == actor || await database.Set<AdministratorEnrollment>().AnyAsync(row => row.UserId == target, token) ||
            await database.Set<AdministratorBootstrapReceipt>().AnyAsync(row => row.UserId == target, token))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        var roles = await new GovernanceGrants(database).ReadRolesAsync(token);
        var reserved = roles.Where(role => role.Name is not null && AdministratorPermissions.Bundles.ContainsKey(role.Name)).Select(role => role.Id).ToArray();
        if (await database.UserRoles.AnyAsync(row => row.UserId == target && reserved.Contains(row.RoleId), token))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
    }

    /// <summary>Projects the finite editor fields without loading credentials or exposing either native stamp on the wire.</summary>
    internal static async Task<UserProfileView> ReadAsync(PlatformDbContext database, string actor, string id, DateTimeOffset expires, CancellationToken token)
    {
        await RequireOrdinaryAsync(database, actor, id, token);
        var row = await database.Users.AsNoTracking().Where(user => user.Id == id)
            .Select(user => new { user.Id, user.UserName, user.Email, user.IsEnabled, user.ConcurrencyStamp }).SingleOrDefaultAsync(token);
        if (row is null || row.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var details = new UserProfileDetails(row.Id, row.UserName!, row.Email, row.IsEnabled, expires);
        if (!UserProfileRules.IsValid(details))
        {
            throw new InvalidDataException();
        }
        return new(details, UserProfileVersion.Create(row.Id, row.ConcurrencyStamp));
    }
}

/// <summary>Contains the complete safe body and its separate resource-bound strong precondition.</summary>
internal sealed record UserProfileView(UserProfileDetails Details, string Version);

/// <summary>Identifies only finite validation, resource, concurrency or eligibility rejections.</summary>
internal enum UserProfileFailure
{
    Invalid, Missing, Conflict, Stale
}

/// <summary>Prevents native exception text or submitted identifier fields from entering HTTP errors.</summary>
internal sealed class UserProfileRejected(UserProfileFailure failure) : Exception
{
    internal UserProfileFailure Failure => failure;
}
