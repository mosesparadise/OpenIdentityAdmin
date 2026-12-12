using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.AuthServer.Features.Accounts;

/// <summary>Commits each ordinary password attempt before sign-in or recovery can look up an account or check a password.</summary>
internal static class OrdinaryPasswordBudget
{
    /// <summary>Uses an atomic conditional update of the migration-seeded row for every eligible password-form submission.</summary>
    internal static async ValueTask<bool> ChargeAsync(ProtocolStorageScope scope, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var admitted = await scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
            var cutoff = now - OrdinarySessionPolicy.WindowSeconds;
            var limit = scope.Services.GetRequiredService<IOptions<OrdinarySessionPolicy>>().Value.AttemptsPerMinute;
            return await db.Set<OrdinarySignInWindow>().Where(row => row.Id == OrdinarySignInWindow.Singleton &&
                    row.StartedAt <= now && (row.StartedAt <= cutoff || row.Attempts < limit))
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Attempts, row => row.StartedAt <= cutoff ? 1 : row.Attempts + 1)
                    .SetProperty(row => row.StartedAt, row => row.StartedAt <= cutoff ? now : row.StartedAt), current) == 1;
        }, token, write: true);
        await transaction.CommitAsync(token);
        return admitted;
    }
}
