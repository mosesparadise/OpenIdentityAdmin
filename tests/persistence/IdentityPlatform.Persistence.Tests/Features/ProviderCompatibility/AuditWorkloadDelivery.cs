using System.Diagnostics;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Drain a finite workload at full speed using the actual worker batches, private spool and independent claim contexts.</summary>
internal sealed class AuditWorkloadDelivery(ManagedSchemaFixture fixture, string directory) : TimeProvider
{
    private const int LeaseSeconds = 60, Batch = 16, SessionJournals = 2, RecoveredAttempts = 2;
    private const AuditJournal Platform = AuditJournal.Platform;
    private readonly IServiceScopeFactory scopes = fixture.Services.GetRequiredService<IServiceScopeFactory>();
    private readonly CancellationToken token = fixture.Token;
    private readonly AuditSpool spool = new(directory);
    private long now = AuditWorkloadData.Now;

    /// <summary>Keep lease time independent of real elapsed time, even on a heavily shared runner.</summary>
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(now);

    /// <summary>Abandon one full batch, drain around it, then advance to expiry and recover it with competing consumers.</summary>
    internal async Task<object> DrainAsync(PlatformDbContext db, AdminSessionDbContext sessions, int platform, int session)
    {
        using var measurements = new DeliveryMeasurements();
        using var metrics = new QueueMetrics(QueueMetrics.Worker, this, WorkQueue.Platform);
        using var sessionMetrics = new QueueMetrics(QueueMetrics.Sessions, this, WorkQueue.Browser, WorkQueue.Ticket);
        var platformDrain = await DrainStoreAsync(db, platform, metrics, measurements, Platform);
        var sessionDrain = await DrainStoreAsync(sessions, session, sessionMetrics, measurements, AuditJournal.Browser, AuditJournal.Ticket);
        var total = platform + session * SessionJournals;
        measurements.RequireCleanDrain(total);
        Assert.Equal(total, Directory.GetFiles(directory).Length);
        return new
        {
            platformDrain,
            sessionDrain
        };
    }

    /// <summary>Each journal starts with an interrupted batch. Exercise the last protected second before advancing to expiry.</summary>
    private async Task<object> DrainStoreAsync<T>(T db, int count, QueueMetrics metrics, DeliveryMeasurements measurements,
        params AuditJournal[] journals) where T : DbContext
    {
        foreach (var journal in journals)
        {
            var candidates = (await AuditSource.DiscoverAsync(db, journal, null, token)).Rows;
            Assert.Equal(Batch, candidates.Length);
            foreach (var candidate in candidates)
            {
                Assert.NotNull(await AuditLeases.ClaimAsync(db, candidate, now, token));
            }
        }
        using var first = Create<T>(metrics);
        using var second = Create<T>(metrics);
        now += LeaseSeconds - 1;
        var backlog = await PollAsync(first, second, count - Batch, journals.Length, measurements);
        await RequireLedgerAsync(db, count * journals.Length, Batch * journals.Length);
        now++;
        var recovery = await PollAsync(first, second, Batch, journals.Length, measurements);
        await RequireLedgerAsync(db, count * journals.Length, 0);
        foreach (var journal in journals)
        {
            Assert.Equal(Batch, await db.Set<AuditDispatch>().CountAsync(row => row.Journal == journal && row.Attempts == RecoveredAttempts, token));
        }
        return new
        {
            backlog,
            recovery
        };
    }

    /// <summary>Each worker owns a scan position and creates fresh contexts for every claim.</summary>
    private AuditDeliveryWorker<T> Create<T>(QueueMetrics metrics) where T : DbContext =>
        new(scopes, this, spool, NullLogger<AuditDeliveryWorker<T>>.Instance, metrics);

    /// <summary>Bound poll count by the single-consumer worst case. Session polls cover both equally sized journals.</summary>
    private async Task<object> PollAsync<T>(AuditDeliveryWorker<T> first, AuditDeliveryWorker<T> second, int pending,
        int journals, DeliveryMeasurements measurements)
        where T : DbContext
    {
        var target = pending * journals;
        var previous = measurements.Confirmations;
        var contended = measurements.Contended;
        var pollsMs = new List<double>();
        for (var offset = 0; offset < pending; offset += Batch)
        {
            var timer = Stopwatch.StartNew();
            await Task.WhenAll(first.PollAsync(token), second.PollAsync(token));
            pollsMs.Add(timer.Elapsed.TotalMilliseconds);
            if (measurements.Confirmations - previous >= target)
            {
                break;
            }
        }
        Assert.Equal(target, measurements.Confirmations - previous);
        return new
        {
            pollsMs,
            confirmed = target,
            contended = measurements.Contended - contended
        };
    }

    /// <summary>Verify both the unexpired claims and the full delivered set directly in the owning store.</summary>
    private async Task RequireLedgerAsync(DbContext db, int total, int pending)
    {
        var rows = db.Set<AuditDispatch>().AsNoTracking();
        Assert.Equal(total, await rows.CountAsync(token));
        Assert.Equal(total - pending, await rows.CountAsync(row => row.DeliveredAt != null && row.DueAt == null, token));
        Assert.Equal(pending, await rows.CountAsync(row => row.DueAt > now && row.Attempts == 1, token));
    }
}
