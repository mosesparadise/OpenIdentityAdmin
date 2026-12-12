using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.AuthServer.Features.Accounts;

/// <summary>Shares the same profile, governance and protocol ordering across ordinary account mutations.</summary>
internal static class AccountTransaction
{
    /// <summary>Serializes account and credential decisions with governance, profile changes, revocation and native issuance.</summary>
    internal static async ValueTask<T> LockedAsync<T>(ProtocolStorageScope scope, Func<PlatformDbContext, CancellationToken, Task<T>> work,
        CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var db = (PlatformDbContext)scope.Owner.Database;
        var value = await scope.Owner.RunAsync(async current =>
        {
            await new CeremonyLocks(db).AcquireAsync(new CeremonyLockPlan(true, false, [], [], profile: true), current);
            await PilotProtocolGate.AcquireAsync(db, current);
            return await work(db, current);
        }, token, write: true);
        await transaction.CommitAsync(token);
        return value;
    }
}
