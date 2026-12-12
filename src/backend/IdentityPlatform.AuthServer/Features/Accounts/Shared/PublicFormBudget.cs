using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts;

/// <summary>Charges registration and self-service reset against independent fixed database windows.</summary>
internal static class PublicFormBudget
{
    private const int RequestLimit = 30, CompletionLimit = 120, WindowSeconds = 60;

    /// <summary>Increments a fixed migration-seeded window with one conditional statement, including at rollover.</summary>
    internal static async ValueTask<bool> ChargeAsync(ProtocolStorageScope scope, int window, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var admitted = await scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
            var cutoff = now - WindowSeconds;
            var limit = window is PublicRequestWindow.Request or PublicRequestWindow.ResetStart ? RequestLimit : CompletionLimit;
            return await db.Set<PublicRequestWindow>().Where(row => row.Id == window && row.StartedAt <= now &&
                    (row.StartedAt <= cutoff || row.Attempts < limit))
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Attempts, row => row.StartedAt <= cutoff ? 1 : row.Attempts + 1)
                    .SetProperty(row => row.StartedAt, row => row.StartedAt <= cutoff ? now : row.StartedAt), current) == 1;
        }, token, write: true);
        await transaction.CommitAsync(token);
        return admitted;
    }
}
