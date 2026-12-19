using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditIntegrity;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Verify = IdentityPlatform.Migrator.Features.AuditIntegrity.Setup;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercise acknowledged local handoffs against synthetic journals in the two real stores.</summary>
public sealed class AuditIntegrityTests
{
    private const string Canary = "private-canary", Created = "UserCreated", Accepted = "Accepted", User = "User";
    private const string Platform = "Platform", Browser = "Browser", Ticket = "Ticket", Postgres = "PostgreSql";
    private const int DigestLength = 64, PageSize = 128, Findings = 3;
    private const long Now = 1700000000;
    private static readonly string Digest = new('A', DigestLength);
    private static readonly HandoffReport Damaged = new(Platform, 0, false, 6, 1, 1, 2, 1, 1);
    private static readonly HandoffReport Absent = new(Browser, 0, false, 1, 0, 1, 0, 0, 0);
    private static readonly HandoffReport Recovered = new(Browser, 0, false, 1, 1, 0, 0, 0, 0);
    private static readonly HandoffReport Intact = new(Ticket, 0, false, 1, 1, 0, 0, 0, 0);

    /// <summary>Verify the production command, stale schema, malformed evidence and recovery with no automatic repair.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AcknowledgedFiles_When_Compared_Then_FindingsPreserveEvidenceAndRestorationClearsDamage(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var token = fixture.Token;
        var connection = db.Database.GetConnectionString()!;
        var directory = Directory.CreateTempSubdirectory();
        var id = Guid.NewGuid();
        var command = new HandoffCommand(provider, connection, directory.FullName, id);
        try
        {
            var prior = provider == Postgres ? AuditInvestigationIndexes.PostgresSessions : AuditInvestigationIndexes.SqlSessions;
            await sessions.GetService<IMigrator>().MigrateAsync(prior, token);
            await command.RequireAsync(Browser, 1, null, token);
            Assert.Equal(prior, (await sessions.Database.GetAppliedMigrationsAsync(token)).Last());
            await sessions.Database.MigrateAsync(token);
            await RequirePlatformAsync(fixture, db, command, token);
            await RequireRecoveryAsync(sessions, command, token);
            await RequirePagesAsync(sessions, command.Directory, token);
        }
        finally { directory.Delete(true); }
    }

    /// <summary>Mix one valid record with a lost file, an altered byte, an altered projection, a symlink and an orphaned receipt.</summary>
    private static async Task RequirePlatformAsync(ManagedSchemaFixture fixture, PlatformDbContext db, HandoffCommand command, CancellationToken token)
    {
        var valid = Intent(command.Id);
        var lost = Intent(Guid.NewGuid());
        var changed = Intent(Guid.NewGuid());
        var linked = Intent(Guid.NewGuid());
        var edited = Intent(Guid.NewGuid());
        var rows = new[] { valid, lost, changed, linked, edited };
        db.AddRange(rows);
        db.AddRange(rows.Select(row => Receipt(AuditJournal.Platform, row.Id)));
        db.Add(Receipt(AuditJournal.Platform, Guid.NewGuid()));
        db.Add(new AuditDispatch { Journal = AuditJournal.Platform, EventId = Guid.NewGuid(), Revision = Guid.NewGuid(), DueAt = Now, Attempts = 1 });
        await db.SaveChangesAsync(token);
        foreach (var row in rows)
        {
            await PublishAsync(db, command.Directory, AuditJournal.Platform, row.Id, token);
        }
        var original = FilePath(command.Directory, AuditJournal.Platform, valid.Id);
        var absent = FilePath(command.Directory, AuditJournal.Platform, lost.Id);
        var modified = FilePath(command.Directory, AuditJournal.Platform, changed.Id);
        var symlink = FilePath(command.Directory, AuditJournal.Platform, linked.Id);
        File.Delete(absent);
        var damaged = await File.ReadAllBytesAsync(modified, token);
        damaged[^1] ^= 1;
        await File.WriteAllBytesAsync(modified, damaged, token);
        File.Delete(symlink);
        File.CreateSymbolicLink(symlink, original);
        edited.Event = Canary;
        await db.SaveChangesAsync(token);
        var before = await fixture.SnapshotAsync(command.Provider);
        var files = Directory.GetFileSystemEntries(command.Directory).Order().ToArray();
        await command.RequireAsync(Platform, Findings, Damaged, token);
        Assert.Equal(files, Directory.GetFileSystemEntries(command.Directory).Order());
        Assert.False(File.Exists(absent));
        Assert.Equal(damaged, await File.ReadAllBytesAsync(modified, token));
        Assert.Equal(original, new FileInfo(symlink).LinkTarget);
        var after = await fixture.SnapshotAsync(command.Provider);
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Keys, key => Assert.True(before[key].SequenceEqual(after[key])));
    }

    /// <summary>Reuse one event ID for all three journals. Restore only a synthetic archived file after the verifier leaves it absent.</summary>
    private static async Task RequireRecoveryAsync(AdminSessionDbContext db, HandoffCommand command, CancellationToken token)
    {
        var time = DateTimeOffset.FromUnixTimeSeconds(Now).UtcTicks;
        db.Add(new BrowserSessionAudit
        {
            Id = command.Id,
            Generation = 1,
            OccurredAt = time,
            CorrelationId = Guid.NewGuid(),
            Operation = BrowserMutation.Establish,
            Subject = Canary,
            SourceSession = Canary
        });
        db.Add(new AdminSessionAudit
        {
            Id = command.Id,
            Digest = Digest,
            Revision = 1,
            OccurredAt = time,
            CorrelationId = Guid.NewGuid(),
            Operation = SessionMutation.Renew,
            Outcome = SessionMutationOutcome.Committed
        });
        db.AddRange(Receipt(AuditJournal.Browser, command.Id), Receipt(AuditJournal.Ticket, command.Id));
        await db.SaveChangesAsync(token);
        await PublishAsync(db, command.Directory, AuditJournal.Browser, command.Id, token);
        await PublishAsync(db, command.Directory, AuditJournal.Ticket, command.Id, token);
        var path = FilePath(command.Directory, AuditJournal.Browser, command.Id);
        var archive = Path.Combine(command.Directory, Canary);
        File.Move(path, archive);
        await command.RequireAsync(Browser, Findings, Absent, token);
        Assert.False(File.Exists(path));
        Assert.Equal(Intact, await HandoffVerification.CheckAsync(db, AuditJournal.Ticket, command.Directory, 0, token));
        File.Move(archive, path);
        await command.RequireAsync(Browser, 0, Recovered, token);
        Assert.Equal(Recovered, await HandoffVerification.CheckAsync(db, AuditJournal.Browser, command.Directory, 0, token));
    }

    /// <summary>Require one lookahead across native GUID ordering, an empty final page and cancellation before any inspection.</summary>
    private static async Task RequirePagesAsync(AdminSessionDbContext db, string directory, CancellationToken token)
    {
        const int PastEnd = 2, Empty = 5;
        db.AddRange(Enumerable.Range(0, PageSize).Select(_ => Receipt(AuditJournal.Ticket, Guid.NewGuid())));
        await db.SaveChangesAsync(token);
        var first = await HandoffVerification.CheckAsync(db, AuditJournal.Ticket, directory, 0, token);
        var last = await HandoffVerification.CheckAsync(db, AuditJournal.Ticket, directory, 1, token);
        Assert.True(first.HasMore);
        Assert.False(last.HasMore);
        Assert.Equal(PageSize, first.Examined);
        Assert.Equal(1, last.Examined);
        Assert.Equal(1, first.Verified + last.Verified);
        Assert.Equal(PageSize, first.MissingSource + last.MissingSource);
        var empty = await HandoffVerification.CheckAsync(db, AuditJournal.Ticket, directory, PastEnd, token);
        Assert.Equal(0, empty.Examined);
        Assert.Equal(Empty, Verify.ExitCode(empty));
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            HandoffVerification.CheckAsync(db, AuditJournal.Ticket, directory, 0, stop.Token));
    }

    /// <summary>Build a synthetic record containing private material that must never be printed.</summary>
    private static SecurityAuditIntent Intent(Guid id) => new()
    {
        Id = id,
        Event = Created,
        Outcome = Accepted,
        ActorType = User,
        ActorId = Canary,
        TargetType = User,
        OccurredAt = Now
    };

    /// <summary>Represent only completed local publication in the synthetic ledger.</summary>
    private static AuditDispatch Receipt(AuditJournal journal, Guid id) => new()
    {
        Journal = journal,
        EventId = id,
        Revision = Guid.NewGuid(),
        DeliveredAt = Now,
        Attempts = 1
    };

    /// <summary>Use actual publisher bytes to check the separate batch projection.</summary>
    private static async Task PublishAsync(DbContext db, string directory, AuditJournal journal, Guid id, CancellationToken token)
    {
        var receipt = Receipt(journal, id);
        await new AuditSpool(directory).PublishAsync(receipt, await AuditSource.ReadAsync(db, receipt, token), token);
    }

    /// <summary>Locate one fixture file without enumerating any external directory.</summary>
    private static string FilePath(string directory, AuditJournal journal, Guid id) =>
        Path.Combine(directory, AuditSpool.FileName(Receipt(journal, id)));
}
