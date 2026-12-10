using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Finds a bounded keyset page of runnable candidates without treating queue visibility as processing authority.</summary>
internal static class AccountDeletionQueue
{
    private const int PollLimit = 16;

    /// <summary>Prunes expired completed receipts and reads one keyset page; each candidate still needs fresh serialized batch checks.</summary>
    internal static async Task<Guid[]> ReadAsync(IServiceScopeFactory factory, TimeProvider clock, Guid? after, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => OwnedAsync(scope, after, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Materializes only identifiers and disposes the actual read transaction before another request can process them.</summary>
    private static async ValueTask<Guid[]> OwnedAsync(ProtocolStorageScope scope, Guid? after, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        await PruneAsync(scope, token);
        var result = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<AccountDeletionJob>().AsNoTracking()
            .Where(row => row.State == AccountDeletionState.Pending && (after == null || row.Id.CompareTo(after.Value) > 0))
            .OrderBy(row => row.Id).Take(PollLimit).Select(row => row.Id).ToArrayAsync(current), token);
        await transaction.CommitAsync(token);
        return result;
    }

    /// <summary>Deletes only expired completed receipts in a bounded conditional write; reservations and audits have separate lifetimes.</summary>
    private static ValueTask PruneAsync(ProtocolStorageScope scope, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var cutoff = scope.Services.GetRequiredService<IOptions<AccountDeletionRetention>>().Value.Cutoff(scope.Owner.Clock.GetUtcNow());
        var query = scope.Owner.Database.Set<AccountDeletionJob>().Where(row => row.State == AccountDeletionState.Completed && row.UpdatedAt <= cutoff);
        var ids = await query.OrderBy(row => row.UpdatedAt).ThenBy(row => row.Id).Select(row => row.Id).Take(PollLimit).ToArrayAsync(current);
        if (ids.Length != 0)
        {
            await query.Where(row => ids.Contains(row.Id)).ExecuteDeleteAsync(current);
        }
    }, token, write: true);
}
