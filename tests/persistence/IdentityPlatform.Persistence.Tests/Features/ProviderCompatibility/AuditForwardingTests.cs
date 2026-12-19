using System.Text;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditForwarding;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Rehearse one-journal forwarding over real loopback TLS with independent receiver files and provider-owned receipts.</summary>
public sealed class AuditForwardingTests
{
    private const string Canary = "private-canary", Event = "UserCreated", Accepted = "Accepted", User = "User";
    private const int PageSize = 128, DigestLength = 64, Total = PageSize + 3;
    private const long Now = 1700000000;
    private const AuditJournal Platform = AuditJournal.Platform, Browser = AuditJournal.Browser, Ticket = AuditJournal.Ticket;
    private static readonly string Digest = new('A', DigestLength);
    private static readonly ForwardReport Confirmed = new(ForwardState.Confirmed, 1, 1, false);

    /// <summary>Only a complete verified page may leave its store. Check both TLS pins, all journal namespaces and immutable source state.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AcknowledgedPages_When_Forwarded_Then_OnlyVerifiedDocumentsReachTheAuthorizedReceiver(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        using var credentials = new CollectorCredentials();
        using var paths = new Paths();
        var token = fixture.Token;
        var receipts = await SeedAsync(db, paths.Local, PageSize + 1, token);
        await SeedSessionsAsync(sessions, paths.Local, receipts[^1].EventId, token);
        var before = await fixture.SnapshotAsync(provider);
        await using var receiver = new DisposableCollector(paths.Remote, Platform);
        await receiver.StartAsync(credentials, token);
        using var client = credentials.Connect(receiver.Port);
        var forwarder = new AuditForwarder(client);
        await RequireIsolationAsync(credentials, receiver, receipts[^1], paths.Local, token);
        await RequirePagesAsync(db, paths.Local, receipts, forwarder, receiver, token);
        await RequireSessionsAsync(sessions, paths, credentials, forwarder, token);
        Assert.Equal(Total, Directory.GetFiles(paths.Remote).Length);
        var after = await fixture.SnapshotAsync(provider);
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Keys, key => Assert.True(before[key].SequenceEqual(after[key])));
    }

    /// <summary>A sibling certificate from the same CA must fail before any HTTP handler runs on either pin mismatch.</summary>
    private static async Task RequireIsolationAsync(CollectorCredentials credentials, DisposableCollector receiver,
        AuditDispatch row, string local, CancellationToken token)
    {
        var document = await ReadAsync(local, row, token);
        using var sender = credentials.Connect(receiver.Port, wrongSender: true);
        using var destination = credentials.Connect(receiver.Port, wrongReceiver: true);
        Assert.NotEqual(ReceiptState.Confirmed, await sender.SendAsync(document, true, token));
        Assert.Equal(ReceiptState.Rejected, await destination.SendAsync(document, true, token));
        Assert.Equal(0, receiver.Requests);
    }

    /// <summary>Damage the final item in the first batch. Earlier items must stay local until the page is restored.</summary>
    private static async Task RequirePagesAsync(PlatformDbContext db, string local, AuditDispatch[] rows,
        AuditForwarder forwarder, DisposableCollector receiver, CancellationToken token)
    {
        const int EmptyPage = 2;
        var damaged = Path.Combine(local, AuditSpool.FileName(rows[PageSize - 1]));
        var original = await File.ReadAllBytesAsync(damaged, token);
        await File.WriteAllBytesAsync(damaged, [0], token);
        Assert.Equal(new ForwardReport(ForwardState.LocalFinding, PageSize, 0, true),
            await forwarder.RunAsync(db, Platform, local, 0, true, token));
        Assert.Equal(0, receiver.Requests);
        await File.WriteAllBytesAsync(damaged, original, token);
        Assert.Equal(new ForwardReport(ForwardState.Confirmed, PageSize, PageSize, true),
            await forwarder.RunAsync(db, Platform, local, 0, true, token));
        Assert.Equal(PageSize, receiver.Writes);
        Assert.Equal(ForwardState.Missing, (await forwarder.RunAsync(db, Platform, local, 1, false, token)).State);
        Assert.Equal(PageSize, receiver.Writes);
        Assert.Equal(Confirmed, await forwarder.RunAsync(db, Platform, local, 1, true, token));
        Assert.Equal(ForwardState.Empty, (await forwarder.RunAsync(db, Platform, local, EmptyPage, true, token)).State);
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            forwarder.RunAsync(db, Platform, local, 0, true, canceled.Token));
        Assert.Equal(rows.Length, receiver.Writes);
    }

    /// <summary>Use one event ID across both stores. A Platform receiver refuses session data even from a trusted client.</summary>
    private static async Task RequireSessionsAsync(AdminSessionDbContext sessions, Paths paths, CollectorCredentials credentials,
        AuditForwarder platform, CancellationToken token)
    {
        Assert.Equal(ForwardState.Rejected, (await platform.RunAsync(sessions, Browser, paths.Local, 0, true, token)).State);
        foreach (var journal in new[] { Browser, Ticket })
        {
            await using var destination = new DisposableCollector(paths.Remote, journal);
            await destination.StartAsync(credentials, token);
            using var client = credentials.Connect(destination.Port);
            Assert.Equal(Confirmed, await new AuditForwarder(client).RunAsync(sessions, journal, paths.Local, 0, true, token));
        }
        foreach (var path in Directory.GetFiles(paths.Remote))
        {
            var bytes = await File.ReadAllBytesAsync(path, token);
            Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(paths.Local, Path.GetFileName(path)), token), bytes);
            var text = Encoding.UTF8.GetString(bytes);
            Assert.DoesNotContain(Canary, text);
            Assert.DoesNotContain(Digest, text);
        }
    }

    /// <summary>Limit replays before storage and resolve uncertainty after storage with the original immutable event key.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_UncertainDelivery_When_Reconciled_Then_OnlyDurableIdenticalBytesAreConfirmed(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        using var credentials = new CollectorCredentials();
        using var paths = new Paths();
        var token = fixture.Token;
        var row = Assert.Single(await SeedAsync(db, paths.Local, 1, token));
        var document = await ReadAsync(paths.Local, row, token);
        var drill = new Drill(db, paths, credentials, token);
        const int Attempts = 2;
        await drill.RequireAsync(CollectorFault.Offline, ForwardState.Unavailable, Attempts);
        await drill.RequireAsync(CollectorFault.SlowDown, ForwardState.Deferred, 1);
        await drill.RequireAsync(CollectorFault.Redirect, ForwardState.Rejected, 1);
        await drill.RequireAsync(CollectorFault.BeforeCommit, ForwardState.Confirmed, Attempts);
        await drill.RequireAsync(CollectorFault.WrongTag, ForwardState.Conflict, 1);
        await drill.RequireAsync(CollectorFault.NoTag, ForwardState.Rejected, 1);
        await drill.RequireAsync(CollectorFault.AfterCommit, ForwardState.Confirmed, 1);
        await drill.RequireRestartAsync(document, row);
        Assert.Equal(document.Bytes, (await ReadAsync(paths.Local, row, token)).Bytes);
    }

    /// <summary>Exercise each fault on a new listener. Only the receiver owns files in its directory.</summary>
    private sealed class Drill(PlatformDbContext db, Paths paths, CollectorCredentials credentials, CancellationToken token)
    {
        /// <summary>Count actual writes so an accidental retry loop or a duplicate PUT after a lost response fails.</summary>
        internal async Task RequireAsync(CollectorFault fault, ForwardState expected, int writes)
        {
            foreach (var file in Directory.GetFiles(paths.Remote))
            {
                File.Delete(file);
            }
            await using var receiver = new DisposableCollector(paths.Remote, Platform) { Fault = fault };
            await receiver.StartAsync(credentials, token);
            using var client = credentials.Connect(receiver.Port);
            var report = await new AuditForwarder(client).RunAsync(db, Platform, paths.Local, 0, true, token);
            Assert.Equal(new ForwardReport(expected, 1, expected == ForwardState.Confirmed ? 1 : 0, false), report);
            Assert.Equal(writes, receiver.Writes);
            const int ProbeAndWrite = 2, LostReply = 3, WithReplay = 4;
            var expectedRequests = fault switch
            {
                CollectorFault.AfterCommit => LostReply,
                CollectorFault.BeforeCommit or CollectorFault.Offline => WithReplay,
                _ => ProbeAndWrite
            };
            Assert.Equal(expectedRequests, receiver.Requests);
            if (fault is CollectorFault.Offline or CollectorFault.SlowDown or CollectorFault.Redirect)
            {
                Assert.Empty(Directory.GetFiles(paths.Remote));
            }
        }

        /// <summary>Recover from disk without process memory. Simultaneous duplicates succeed. A conflict never replaces the original.</summary>
        internal async Task RequireRestartAsync(ForwardDocument document, AuditDispatch row)
        {
            await using var receiver = new DisposableCollector(paths.Remote, Platform);
            await receiver.StartAsync(credentials, token);
            using var client = credentials.Connect(receiver.Port);
            var forwarder = new AuditForwarder(client);
            Assert.Equal(Confirmed, await forwarder.RunAsync(db, Platform, paths.Local, 0, false, token));
            Assert.Equal(Confirmed, await forwarder.RunAsync(db, Platform, paths.Local, 0, true, token));
            Assert.Equal(0, receiver.Writes);
            var stored = Assert.Single(Directory.GetFiles(paths.Remote));
            Assert.Equal(document.Bytes, await File.ReadAllBytesAsync(stored, token));
            File.Delete(stored);
            var duplicate = await Task.WhenAll(client.SendAsync(document, true, token), client.SendAsync(document, true, token));
            Assert.All(duplicate, state => Assert.Equal(ReceiptState.Confirmed, state));
            Assert.Single(Directory.GetFiles(paths.Remote));
            var otherJournal = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(document.Bytes).Replace(Platform.ToString(), Browser.ToString(), StringComparison.Ordinal));
            Assert.False(otherJournal.SequenceEqual(document.Bytes));
            await File.WriteAllBytesAsync(stored, otherJournal, token);
            Assert.Equal(ReceiptState.Conflict, await client.SendAsync(ForwardDocument.Stage(row, otherJournal)!, false, token));
            byte[] conflict = [1];
            await File.WriteAllBytesAsync(stored, conflict, token);
            Assert.Equal(ReceiptState.Conflict, await client.SendAsync(document, true, token));
            var writes = receiver.Writes;
            Assert.Equal(ForwardState.Conflict, (await forwarder.RunAsync(db, Platform, paths.Local, 0, true, token)).State);
            Assert.Equal(writes, receiver.Writes);
            Assert.Equal(conflict, await File.ReadAllBytesAsync(stored, token));
        }
    }

    /// <summary>Publish synthetic redacted data with one extra pending row that must never enter a sweep.</summary>
    private static async Task<AuditDispatch[]> SeedAsync(PlatformDbContext db, string directory, int count, CancellationToken token)
    {
        for (var index = 0; index < count; index++)
        {
            var audit = new SecurityAuditIntent
            {
                OccurredAt = Now,
                Event = Event,
                Outcome = Accepted,
                ActorType = User,
                TargetType = User,
                ActorId = Canary,
                TargetId = Canary
            };
            db.Add(audit);
            db.Add(Receipt(Platform, audit.Id));
        }
        db.Add(new AuditDispatch { Journal = Platform, EventId = Guid.NewGuid(), Revision = Guid.NewGuid(), DueAt = Now, Attempts = 1 });
        await db.SaveChangesAsync(token);
        var rows = await db.Set<AuditDispatch>().Where(row => row.DeliveredAt != null).OrderBy(row => row.EventId).ToArrayAsync(token);
        foreach (var row in rows)
        {
            await new AuditSpool(directory).PublishAsync(row, await AuditSource.ReadAsync(db, row, token), token);
        }
        return rows;
    }

    /// <summary>Deliberately reuse the final Platform ID for the independent session journal namespaces.</summary>
    private static async Task SeedSessionsAsync(AdminSessionDbContext db, string directory, Guid id, CancellationToken token)
    {
        var time = DateTimeOffset.FromUnixTimeSeconds(Now).UtcTicks;
        db.Add(new BrowserSessionAudit
        {
            Id = id,
            Generation = 1,
            OccurredAt = time,
            CorrelationId = Guid.NewGuid(),
            Operation = BrowserMutation.Establish,
            Subject = Canary,
            SourceSession = Canary
        });
        db.Add(new AdminSessionAudit
        {
            Id = id,
            Digest = Digest,
            Revision = 1,
            OccurredAt = time,
            CorrelationId = Guid.NewGuid(),
            Operation = SessionMutation.Renew,
            Outcome = SessionMutationOutcome.Committed
        });
        var rows = new[] { Receipt(Browser, id), Receipt(Ticket, id) };
        db.AddRange(rows);
        await db.SaveChangesAsync(token);
        foreach (var row in rows)
        {
            await new AuditSpool(directory).PublishAsync(row, await AuditSource.ReadAsync(db, row, token), token);
        }
    }

    /// <summary>Construct a completed local acknowledgement without asserting downstream delivery.</summary>
    private static AuditDispatch Receipt(AuditJournal journal, Guid id) => new()
    {
        Journal = journal,
        EventId = id,
        Revision = Guid.NewGuid(),
        Attempts = 1,
        DeliveredAt = Now
    };

    /// <summary>Use the synthetic original to exercise duplicate and conflicting requests directly.</summary>
    private static async Task<ForwardDocument> ReadAsync(string root, AuditDispatch row, CancellationToken token) =>
        ForwardDocument.Stage(row, await File.ReadAllBytesAsync(Path.Combine(root, AuditSpool.FileName(row)), token))!;

    /// <summary>Keep the two independent private filesystem roots alive across receiver restarts.</summary>
    private sealed class Paths : IDisposable
    {
        internal string Local { get; } = Directory.CreateTempSubdirectory().FullName;
        internal string Remote { get; } = Directory.CreateTempSubdirectory().FullName;

        /// <summary>Remove only the disposable test copies.</summary>
        public void Dispose()
        {
            Directory.Delete(Local, true);
            Directory.Delete(Remote, true);
        }
    }
}
