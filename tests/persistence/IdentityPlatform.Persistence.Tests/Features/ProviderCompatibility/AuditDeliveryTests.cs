using System.Data.Common;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercise real delivery state, provider ownership, replay and a private Linux spool without a network destination.</summary>
public sealed class AuditDeliveryTests
{
    private const string Postgres = "PostgreSql", Canary = "private-canary", Accepted = "Accepted", User = "User";
    private const string Created = "UserCreated", Action = "action", Audit = "audit", Extension = ".json", Files = "*.json";
    private const string Correlation = "correlation", Related = "relatedCorrelation", Unknown = "withheld", ActorId = "actorId";
    private const string Established = "BrowserLoginEstablished", Renewed = "TicketRenewed", Invalid = "invalid";
    private const int Lease = 60, Attempts = 6, Hour = 3600, Batch = 16, DigestLength = 64, FilesExpected = 4;
    private const int PlatformCount = 2;
    private const string Guard = "Audit delivery history prevents downgrade";
    private const long Now = 1800000000;
    private static readonly string Digest = new('A', DigestLength);

    /// <summary>Two independent connections must not own the same revision, even after a lost acknowledgement.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_CompetingDispatchers_When_PublicationLosesAcknowledgement_Then_OnlyCurrentLeaseCanComplete(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var first = fixture.Scope();
        await using var second = fixture.Scope();
        var db = first.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var other = second.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var source = Intent();
        db.Add(source);
        await db.SaveChangesAsync(token);
        var candidate = Assert.Single((await AuditSource.DiscoverAsync(db, AuditJournal.Platform, null, token)).Rows);
        var claim = await RaceAsync(db, other, candidate, Now, token);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var spool = new AuditSpool(directory.FullName);
            var payload = await AuditSource.ReadAsync(db, claim, token);
            await spool.PublishAsync(claim, payload, token);
            var file = Assert.Single(directory.GetFiles());
            var original = await File.ReadAllBytesAsync(file.FullName, token);
            Assert.Empty(await AuditLeases.DueAsync(other, AuditJournal.Platform, Now + Lease - 1, token));
            var due = Assert.Single(await AuditLeases.DueAsync(other, AuditJournal.Platform, Now + Lease, token));
            Assert.False(await AuditLeases.FinishAsync(db, claim, Now + Lease, true, token));
            var recovered = await RaceAsync(db, other, due, Now + Lease, token);
            Assert.False(await AuditLeases.FinishAsync(db, claim, Now, false, token));
            await new AuditSpool(directory.FullName).PublishAsync(recovered, await AuditSource.ReadAsync(other, recovered, token), token);
            Assert.True(await AuditLeases.FinishAsync(other, recovered, Now + Lease, true, token));
            Assert.False(await AuditLeases.FinishAsync(db, recovered, Now + Lease, false, token));
            Assert.Equal(original, await File.ReadAllBytesAsync(Assert.Single(directory.GetFiles()).FullName, token));
            Assert.Empty(await AuditLeases.DueAsync(db, AuditJournal.Platform, Now + Hour, token));
            Assert.Empty((await AuditSource.DiscoverAsync(db, AuditJournal.Platform, null, token)).Rows);
            await RequireLateCommitAsync(db, other, token);
            await RequirePlatformGuardAsync(fixture, db, provider);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Run real inserts or conditional updates through distinct provider contexts.</summary>
    private static async Task<AuditDispatch> RaceAsync(DbContext db, DbContext other, AuditDispatch candidate, long now, CancellationToken token)
    {
        var attempts = await Task.WhenAll(AuditLeases.ClaimAsync(db, candidate, now, token), AuditLeases.ClaimAsync(other, candidate, now, token));
        return Assert.Single(attempts.OfType<AuditDispatch>());
    }

    /// <summary>Committed history is picked up even if its occurrence precedes delivered records. An aborted mutation leaves no work.</summary>
    private static async Task RequireLateCommitAsync(DbContext db, DbContext other, CancellationToken token)
    {
        await using (var transaction = await db.Database.BeginTransactionAsync(token))
        {
            db.Add(Intent());
            await db.SaveChangesAsync(token);
            await transaction.RollbackAsync(token);
        }
        Assert.Empty((await AuditSource.DiscoverAsync(other, AuditJournal.Platform, null, token)).Rows);
        db.AddRange(Enumerable.Range(0, Batch + 1).Select(_ => Intent(Now - 1)));
        await db.SaveChangesAsync(token);
        var start = await AuditSource.DiscoverAsync(other, AuditJournal.Platform, null, token);
        Assert.Equal(Batch, start.Rows.Length);
        Assert.NotNull(start.Next);
        var late = Intent(Now - Hour);
        late.Id = new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        db.Add(late);
        await db.SaveChangesAsync(token);
        var end = await AuditSource.DiscoverAsync(other, AuditJournal.Platform, start.Next, token);
        Assert.DoesNotContain(Assert.Single(end.Rows).EventId, start.Rows.Select(row => row.EventId));
        Assert.Null(end.Next);
        var wrapped = await AuditSource.DiscoverAsync(other, AuditJournal.Platform, end.Next, token);
        Assert.Equal(late.Id, wrapped.Rows[0].EventId);
    }

    /// <summary>A conflicting private file must survive unchanged while unrelated records are sent and the failing work backs off.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_SeparateJournals_When_AFileConflicts_Then_OtherEventsProgressAndRetryRecovers(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var token = fixture.Token;
        var row = Intent();
        var hidden = Intent();
        hidden.Event = Canary;
        db.AddRange(row, hidden);
        await db.SaveChangesAsync(token);
        var prior = provider == Postgres ? AuditInvestigationIndexes.PostgresSessions : AuditInvestigationIndexes.SqlSessions;
        await sessions.GetService<IMigrator>().MigrateAsync(prior, token);
        await sessions.Database.MigrateAsync(token);
        await SeedSessionsAsync(sessions, row, token);
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var spool = new AuditSpool(directory.FullName);
            var clock = new Clock();
            var scopes = fixture.Services.GetRequiredService<IServiceScopeFactory>();
            using var witness = new DeliveryMeasurements();
            using var platformMetrics = new QueueMetrics(QueueMetrics.Worker, clock, WorkQueue.Platform);
            using var sessionMetrics = new QueueMetrics(QueueMetrics.Sessions, clock, WorkQueue.Browser, WorkQueue.Ticket);
            using var worker = new AuditDeliveryWorker<PlatformDbContext>(scopes, clock, spool, NullLogger<AuditDeliveryWorker<PlatformDbContext>>.Instance, platformMetrics);
            using var bff = new AuditDeliveryWorker<AdminSessionDbContext>(scopes, clock, spool, NullLogger<AuditDeliveryWorker<AdminSessionDbContext>>.Instance, sessionMetrics);
            await RequireBackoffAsync(db, worker, clock, directory.FullName, row.Id, token);
            Assert.Empty(await sessions.Set<AuditDispatch>().AsNoTracking().ToArrayAsync(token));
            await RequireHostedAsync(bff, sessions, witness, token);
            await bff.PollAsync(token);
            Assert.Equal(2, await sessions.Set<AuditDispatch>().CountAsync(value => value.DeliveredAt != null, token));
            RequireFiles(directory, row);
            using var stop = new CancellationTokenSource();
            await stop.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.PollAsync(stop.Token));
            witness.RequireRecovery();
            await RequireGuardAsync(sessions, prior, token);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Start the actual background loop and cancel its idle delay after both journal acknowledgements.</summary>
    private static async Task RequireHostedAsync(AuditDeliveryWorker<AdminSessionDbContext> bff, AdminSessionDbContext db, DeliveryMeasurements witness, CancellationToken token)
    {
        const int expected = 2, waitMilliseconds = 100, timeoutSeconds = 30;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        await bff.StartAsync(token);
        try
        {
            while (!witness.SessionConfirmed || await db.Set<AuditDispatch>().CountAsync(row => row.DeliveredAt != null, deadline.Token) != expected)
            {
                await Task.Delay(waitMilliseconds, deadline.Token);
            }
        }
        finally { await bff.StopAsync(token); }
        Assert.True(bff.ExecuteTask?.IsCompleted);
    }

    /// <summary>EF commits each downgrade separately. Verify the empty findings delta, the blocked ledger step and the exact round trip.</summary>
    private static async Task RequirePlatformGuardAsync(ManagedSchemaFixture fixture, PlatformDbContext db, string provider)
    {
        var current = await fixture.SnapshotAsync(provider);
        var expected = AuditInvestigationIndexes.BeforeFindings(provider, current);
        var delivery = provider == Postgres ? AuditInvestigationIndexes.PostgresPlatformDelivery : AuditInvestigationIndexes.SqlPlatformDelivery;
        await fixture.MigrateAsync(delivery);
        ConsentPolicyUpgradeTests.RequireSame(expected, await fixture.SnapshotAsync(provider));
        var prior = provider == Postgres ? AuditInvestigationIndexes.PostgresMigration : AuditInvestigationIndexes.SqlMigration;
        await RequireGuardAsync(db, prior, fixture.Token);
        ConsentPolicyUpgradeTests.RequireSame(expected, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(null);
        AuditInvestigationIndexes.RequireRecreatedFindings(provider, current, await fixture.SnapshotAsync(provider));
    }

    /// <summary>Reject invisible queue states and prove that a populated downgrade preserves every receipt and migration.</summary>
    private static async Task RequireGuardAsync(DbContext db, string prior, CancellationToken token)
    {
        var delivered = db.Set<AuditDispatch>().AsNoTracking().Where(row => row.DeliveredAt != null).OrderBy(row => row.Journal).ThenBy(row => row.EventId);
        var before = await delivered.Select(row => row.Revision).ToArrayAsync(token);
        Assert.NotEmpty(before);
        var migrations = await db.Database.GetAppliedMigrationsAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => delivered.ExecuteUpdateAsync(update => update.SetProperty(row => row.DeliveredAt, (long?)null), token));
        var blocked = await Assert.ThrowsAnyAsync<DbException>(() => db.GetService<IMigrator>().MigrateAsync(prior, token));
        Assert.Contains(Guard, blocked.Message);
        Assert.Equal(migrations, await db.Database.GetAppliedMigrationsAsync(token));
        Assert.Equal(before, await delivered.Select(row => row.Revision).ToArrayAsync(token));
    }

    /// <summary>Probe poison hourly after bounded exponential delays, then resume without rewriting the intent.</summary>
    private static async Task RequireBackoffAsync(PlatformDbContext db, AuditDeliveryWorker<PlatformDbContext> worker, Clock clock,
        string directory, Guid id, CancellationToken token)
    {
        var key = AuditSpool.Key(new AuditDispatch { Journal = AuditJournal.Platform, EventId = id });
        var conflict = Path.Combine(directory, key + Extension);
        await File.WriteAllTextAsync(conflict, Invalid, token);
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(conflict, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        var rows = db.Set<AuditDispatch>().AsNoTracking();
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            await worker.PollAsync(token);
            var failed = await rows.SingleAsync(row => row.EventId == id, token);
            Assert.Equal(attempt, failed.Attempts);
            Assert.Null(failed.DeliveredAt);
            const int first = 5;
            var delay = attempt == Attempts ? Hour : first << (attempt - 1);
            Assert.Equal(clock.Seconds + delay, failed.DueAt);
            Assert.Equal(new QueueSample(1, false, 0, clock.Seconds),
                await QueueSample.ReadAsync(db, WorkQueue.Platform, clock.Seconds, token));
            clock.Seconds += delay - 1;
            await worker.PollAsync(token);
            Assert.Equal(failed.Revision, (await rows.SingleAsync(row => row.EventId == id, token)).Revision);
            clock.Seconds++;
        }
        Assert.Equal(Invalid, await File.ReadAllTextAsync(conflict, token));
        Assert.Equal(1, await rows.CountAsync(row => row.DeliveredAt != null, token));
        File.Delete(conflict);
        await worker.PollAsync(token);
        Assert.Equal(PlatformCount, await rows.CountAsync(row => row.DeliveredAt != null && row.DueAt == null, token));
        Assert.Equal(PlatformCount, await db.Set<SecurityAuditIntent>().CountAsync(token));
        Assert.Equal(new QueueSample(0, false, 0, clock.Seconds),
            await QueueSample.ReadAsync(db, WorkQueue.Platform, clock.Seconds, token));
    }

    /// <summary>Check the actual handoff bytes for leaked selectors, event IDs, bindings and private values.</summary>
    private static void RequireFiles(DirectoryInfo directory, SecurityAuditIntent source)
    {
        var documents = directory.GetFiles(Files).Select(file => File.ReadAllText(file.FullName)).ToArray();
        Assert.Equal(FilesExpected, documents.Length);
        foreach (var document in documents)
        {
            foreach (var secret in new[] { Canary, Digest, source.Id.ToString(), source.CorrelationId.ToString() })
            {
                Assert.DoesNotContain(secret, document);
            }
        }
        var events = documents.Select(text => JsonSerializer.Deserialize<JsonElement>(text).GetProperty(Audit))
            .ToDictionary(row => row.GetProperty(Action).GetString()!);
        Assert.Equal(events[Created].GetProperty(Correlation).GetString(), events[Established].GetProperty(Related).GetString());
        Assert.Equal(JsonValueKind.Null, events[Renewed].GetProperty(ActorId).ValueKind);
        Assert.Equal(JsonValueKind.Null, events[Unknown].GetProperty(ActorId).ValueKind);
    }

    /// <summary>Deliberately reuse the row ID across all journals to prove namespace isolation.</summary>
    private static async Task SeedSessionsAsync(AdminSessionDbContext sessions, SecurityAuditIntent source, CancellationToken token)
    {
        sessions.Add(new BrowserSessionAudit
        {
            Id = source.Id,
            CorrelationId = Guid.NewGuid(),
            RelatedCorrelationId = source.CorrelationId,
            Generation = 1,
            OccurredAt = DateTimeOffset.FromUnixTimeSeconds(Now).UtcTicks,
            Operation = BrowserMutation.Establish,
            Subject = Canary,
            SourceSession = Canary
        });
        sessions.Add(new AdminSessionAudit
        {
            Id = source.Id,
            CorrelationId = Guid.NewGuid(),
            Digest = Digest,
            Revision = 1,
            OccurredAt = DateTimeOffset.FromUnixTimeSeconds(Now).UtcTicks,
            Operation = SessionMutation.Renew,
            Outcome = SessionMutationOutcome.Committed
        });
        await sessions.SaveChangesAsync(token);
    }

    /// <summary>Keep opaque binding text outside the approved public identifier grammar.</summary>
    private static SecurityAuditIntent Intent(long instant = Now) => new()
    {
        OccurredAt = instant,
        Event = Created,
        Outcome = Accepted,
        ActorType = User,
        ActorId = Canary,
        TargetType = User,
        TargetId = Canary
    };

    /// <summary>Advance scheduled retries deterministically.</summary>
    private sealed class Clock : TimeProvider
    {
        internal long Seconds { get; set; } = Now;

        /// <summary>Read the chosen UTC second.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Seconds);
    }
}
