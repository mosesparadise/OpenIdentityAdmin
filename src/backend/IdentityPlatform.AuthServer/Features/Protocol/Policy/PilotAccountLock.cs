using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Protocol.Policy;

/// <summary>Serializes session and authorization-code creation with disablement of their exact native account.</summary>
internal static class PilotAccountLock
{
    /// <summary>Takes a transaction-owned row lock without changing either stamp, then verifies the exact subject and original stamp.</summary>
    internal static async Task<bool> AcquireAsync(PlatformDbContext database, string userId, string? stamp, CancellationToken cancellation)
    {
        if (database.Database.CurrentTransaction is null || string.IsNullOrEmpty(stamp))
        {
            throw new InvalidOperationException();
        }
        var target = ClosedAccountSubject.LiveUsers(database).Where(row => row.Id == userId && row.IsEnabled && row.SecurityStamp == stamp);
        if (await target.ExecuteUpdateAsync(update => update.SetProperty(row => row.IsEnabled, row => row.IsEnabled), cancellation) != 1)
        {
            return false;
        }
        var current = await target.AsNoTracking().Select(row => new { row.Id, row.SecurityStamp }).SingleAsync(cancellation);
        return current.Id == userId && current.SecurityStamp == stamp;
    }
}
