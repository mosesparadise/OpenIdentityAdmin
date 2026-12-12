using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Worker.Features.Users;

/// <summary>Reclaims ended issuer-account sessions without changing audit, grants or other session types.</summary>
internal sealed class OrdinarySessionWorker(IServiceScopeFactory scopes, TimeProvider clock, IOptions<OrdinarySessionPolicy> policy,
    ILogger<OrdinarySessionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private static readonly Action<ILogger, Exception?> Unavailable = LoggerMessage.Define(LogLevel.Warning,
        new EventId(4001, nameof(Unavailable)), "Ordinary issuer session cleanup is unavailable.");

    /// <summary>Drains full batches through separate bounded requests; idle polls and source failures wait for the next interval.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await RunAsync(stoppingToken) == OrdinarySessionRetention.BatchSize)
                {
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
            catch { Unavailable(logger, null); }
            await Task.Delay(PollInterval, clock, stoppingToken);
        }
    }

    /// <summary>Owns the single conditional database command and joins its scope before another batch starts.</summary>
    private async Task<int> RunAsync(CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(scopes, async (scope, current) =>
            {
                scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
                await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
                var count = await scope.Owner.RunAsync(async cancellation =>
                {
                    var now = clock.GetUtcNow();
                    var expired = now.ToUnixTimeSeconds();
                    var resets = await scope.Owner.Database.Set<ResetCooldown>().Where(row => row.ExpiresAt <= expired)
                        .OrderBy(row => row.ExpiresAt).ThenBy(row => row.Subject).Take(OrdinarySessionRetention.BatchSize).ExecuteDeleteAsync(cancellation);
                    var registrations = await scope.Owner.Database.Set<RegistrationRequest>().Where(row => row.ExpiresAt <= expired)
                        .OrderBy(row => row.ExpiresAt).ThenBy(row => row.Id).Take(OrdinarySessionRetention.BatchSize).ExecuteDeleteAsync(cancellation);
                    var sessions = await OrdinarySessionRetention.PruneAsync(scope.Owner.Database, policy.Value, now, cancellation);
                    return Math.Max(resets, Math.Max(registrations, sessions));
                }, current, write: true);
                await transaction.CommitAsync(current);
                return count;
            });
        }
        finally { await request.DrainAsync(); }
    }
}
