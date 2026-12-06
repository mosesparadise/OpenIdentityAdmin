using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Binds unlock review to the exact native account and lockout state.</summary>
internal static class UnlockTarget
{
    private const string Domain = "user-unlock-v1";

    /// <summary>Checks ordinary-user eligibility and reads the native lockout under the current authority.</summary>
    internal static async Task<UnlockView> ReadAsync(PlatformDbContext database, string actor, string id, DateTimeOffset expiry,
        TimeProvider clock, CancellationToken token)
    {
        await RequireAsync(database, actor, id, token);
        var user = await database.Users.AsNoTracking().Where(row => row.Id == id).Select(row => new PlatformUser
        {
            Id = row.Id,
            UserName = row.UserName,
            IsEnabled = row.IsEnabled,
            LockoutEnabled = row.LockoutEnabled,
            LockoutEnd = row.LockoutEnd,
            AccessFailedCount = row.AccessFailedCount,
            ConcurrencyStamp = row.ConcurrencyStamp
        }).SingleOrDefaultAsync(token);
        return Observe(user, id, expiry, clock.GetUtcNow());
    }

    /// <summary>Rejects machine and privileged subjects before disclosing account or lockout state.</summary>
    internal static async Task RequireAsync(PlatformDbContext database, string actor, string id, CancellationToken token)
    {
        await UserProfileTarget.RequireOrdinaryAsync(database, actor, id, token);
        if (MachineClientRules.IsMachineSubject(id))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await MembershipTarget.RequireOrdinaryClaimsAsync(database, id, token);
    }

    /// <summary>Computes the strong version from the same native snapshot used for a conditional update.</summary>
    internal static UnlockView Observe(PlatformUser? user, string id, DateTimeOffset expiry, DateTimeOffset now)
    {
        if (user is null || user.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var locked = user.LockoutEnabled && user.LockoutEnd >= now;
        var limit = locked && user.LockoutEnd < expiry ? user.LockoutEnd.Value.ToUniversalTime() : expiry;
        var status = new AccountLockout(id, user.UserName!, user.IsEnabled, locked, limit);
        if (!status.IsValid(id) || string.IsNullOrEmpty(user.ConcurrencyStamp) || user.AccessFailedCount < 0)
        {
            throw new InvalidDataException();
        }
        var version = UserProfileVersion.Create(Domain, JsonSerializer.Serialize(new
        {
            id,
            user.UserName,
            user.IsEnabled,
            user.ConcurrencyStamp,
            user.LockoutEnabled,
            user.LockoutEnd,
            user.AccessFailedCount,
            locked
        }));
        return new(status, version);
    }
}

/// <summary>Pairs the public account lockout observation with its action-specific validator.</summary>
internal sealed record UnlockView(AccountLockout Details, string Version);

/// <summary>Binds the target and explicit confirmation to the observation the administrator reviewed.</summary>
internal sealed record UnlockIntent(string Id, UnlockUser Input, string Version);
