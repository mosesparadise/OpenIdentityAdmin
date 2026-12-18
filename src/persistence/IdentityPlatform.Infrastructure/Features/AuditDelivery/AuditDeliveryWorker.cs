using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Deliver only local journal entries, without keeping a transaction or connection open over the filesystem.</summary>
internal sealed class AuditDeliveryWorker<T>(IServiceScopeFactory scopes, TimeProvider clock, AuditSpool spool,
    ILogger<AuditDeliveryWorker<T>> logger, QueueMetrics metrics) : BackgroundService where T : DbContext
{
    private readonly Dictionary<AuditJournal, Guid?> positions = [];
    private const int PollSeconds = 15, BusySeconds = 1, AttemptSeconds = 20;
    private const string Unavailable = "Audit delivery could not confirm handoff for {Journal}.";
    private const string Poison = "Audit delivery will probe a repeatedly failing {Journal} record hourly.";
    private const string Progress = "Audit delivery confirmed {Count} records for {Journal}.";
    private static readonly Action<ILogger, AuditJournal, Exception?> Failure =
        LoggerMessage.Define<AuditJournal>(LogLevel.Warning, new EventId(1, nameof(Failure)), Unavailable);
    private static readonly Action<ILogger, AuditJournal, Exception?> Delayed =
        LoggerMessage.Define<AuditJournal>(LogLevel.Error, new EventId(2, nameof(Delayed)), Poison);
    private static readonly Action<ILogger, int, AuditJournal, Exception?> Confirmed =
        LoggerMessage.Define<int, AuditJournal>(LogLevel.Information, new EventId(3, nameof(Confirmed)), Progress);

    /// <summary>Keep each journal independent and throttle catch-up after a disabled interval.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var busy = await PollAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(busy ? BusySeconds : PollSeconds), clock, stoppingToken);
        }
    }

    /// <summary>Resolve journals strictly from the host's registered context type.</summary>
    internal async Task<bool> PollAsync(CancellationToken token)
    {
        if (typeof(T) == typeof(PlatformDbContext))
        {
            return await BatchAsync(AuditJournal.Platform, token);
        }
        if (typeof(T) != typeof(AdminSessionDbContext))
        {
            throw new InvalidOperationException();
        }
        var browser = await BatchAsync(AuditJournal.Browser, token);
        var ticket = await BatchAsync(AuditJournal.Ticket, token);
        return browser || ticket;
    }

    /// <summary>Bound both discovery and retries. A single failed document cannot block a different event.</summary>
    private async Task<bool> BatchAsync(AuditJournal journal, CancellationToken token)
    {
        var retry = await ProcessAsync(journal, true, token);
        var discover = await ProcessAsync(journal, false, token);
        return retry || discover;
    }

    /// <summary>Isolate the retry path from discovery errors and limit the number of journal keys examined per pass.</summary>
    private async Task<bool> ProcessAsync(AuditJournal journal, bool retry, CancellationToken token)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<T>();
            AuditDispatch[] candidates;
            if (retry)
            {
                candidates = await AuditLeases.DueAsync(db, journal, Now(), token);
            }
            else
            {
                (candidates, positions[journal]) = await AuditSource.DiscoverAsync(db, journal, positions.GetValueOrDefault(journal), token);
                metrics.Discover(journal, candidates.Length);
            }
            var count = 0;
            foreach (var candidate in candidates)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (await DeliverAsync(candidate, token))
                    {
                        count++;
                    }
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception)
                {
                    metrics.Record(journal, DeliveryOutcome.Unconfirmed);
                    Failure(logger, journal, null);
                }
            }
            if (count > 0)
            {
                Confirmed(logger, count, journal, null);
            }
            return retry ? candidates.Length >= AuditLeases.Batch && count > 0 : positions[journal].HasValue;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            metrics.Record(journal, DeliveryOutcome.ReadFailure);
            Failure(logger, journal, null);
            return false;
        }
    }

    /// <summary>Leave ambiguous shutdowns leased. Replay checks the original file and never reruns the business mutation.</summary>
    private async Task<bool> DeliverAsync(AuditDispatch candidate, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(AttemptSeconds));
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<T>();
        var claim = await AuditLeases.ClaimAsync(db, candidate, Now(), deadline.Token);
        if (claim is null)
        {
            metrics.Record(candidate.Journal, DeliveryOutcome.Contended);
            return false;
        }
        var delivered = false;
        try
        {
            var entry = await AuditSource.ReadAsync(db, claim, deadline.Token);
            await spool.PublishAsync(claim, entry, deadline.Token);
            delivered = true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            var report = claim.Attempts >= AuditLeases.SlowRetry ? Delayed : Failure;
            report(logger, claim.Journal, null);
        }
        token.ThrowIfCancellationRequested();
        if (!await AuditLeases.FinishAsync(db, claim, Now(), delivered, token))
        {
            metrics.Record(claim.Journal, DeliveryOutcome.Unconfirmed);
            Failure(logger, claim.Journal, null);
            return false;
        }
        var retry = claim.Attempts >= AuditLeases.SlowRetry ? DeliveryOutcome.SlowRetry : DeliveryOutcome.Retry;
        metrics.Record(claim.Journal, delivered ? DeliveryOutcome.Confirmed : retry);
        return delivered;
    }

    /// <summary>Use UTC seconds for persisted leases on both engines.</summary>
    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();
}
