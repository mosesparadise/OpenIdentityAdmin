using System.Diagnostics;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.AuditRetention;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Planner = IdentityPlatform.Migrator.Features.AuditRetention.Setup;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Probe actual store histories with tied ages, uncommitted delivery, evidence links and overlapping journal IDs.</summary>
public sealed class AuditRetentionTests
{
    private const long Now = 1700000000, Day = 86400, Cutoff = Now - Day;
    private const int Days = 1, Limit = 128, DigestLength = 64;
    private const string Event = "UserCreated", User = "User", Accepted = "Accepted", Secret = "private-canary";
    private const string Deployment = "deployment-operator", Job = "SubjectGrantJob";
    private static readonly JournalEstimate PlatformEstimate = new(13, false, 1, 2, 8, 1, 1);
    private static readonly JournalEstimate BrowserEstimate = new(4, false, 0, 1, 2, 0, 1);
    private static readonly JournalEstimate TicketEstimate = new(3, false, 1, 0, 1, 0, 1);
    private static readonly long Ticks = DateTimeOffset.FromUnixTimeSeconds(Cutoff).UtcTicks;
    private static readonly string Digest = new('A', DigestLength);
    private static readonly string Bound = new('B', DigestLength);

    /// <summary>Require a conservative aggregate on both engines and compare physical evidence before and after the real command.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_RetainedEvidence_When_Planning_Then_OnlyIsolatedDeliveredHistoryIsACandidate(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var token = fixture.Token;
        var connection = db.Database.GetConnectionString()!;
        await RequireStaleStoreAsync(provider, sessions, connection, token);
        var shared = Guid.NewGuid();
        var across = Guid.NewGuid();
        var incoming = Guid.NewGuid();
        SeedPlatform(db, shared, across, incoming);
        SeedSessions(sessions, shared, across, incoming);
        await db.SaveChangesAsync(token);
        await sessions.SaveChangesAsync(token);
        var before = await fixture.SnapshotAsync(provider);
        var plan = await Planner.PlanAsync(fixture.Services, Days, new Clock(), token);
        Assert.True(plan.DryRun);
        Assert.Equal(Cutoff, plan.CutoffUtc.ToUnixTimeSeconds());
        Assert.Equal(PlatformEstimate, plan.Platform);
        Assert.Equal(BrowserEstimate, plan.Browser);
        Assert.Equal(TicketEstimate, plan.Ticket);
        await RequireCommandAsync(provider, connection, shared, token);
        var after = await fixture.SnapshotAsync(provider);
        Assert.Equal(before.Count, after.Count);
        Assert.All(before.Keys, key => Assert.True(before[key].SequenceEqual(after[key])));
        await RequireLimitAsync(fixture, db);
    }

    /// <summary>A stale second store must suppress all output and stay untouched until the fixture upgrades it explicitly.</summary>
    private static async Task RequireStaleStoreAsync(string provider, AdminSessionDbContext sessions, string connection, CancellationToken token)
    {
        const string Postgres = "PostgreSql";
        var prior = provider == Postgres ? AuditInvestigationIndexes.PostgresSessions : AuditInvestigationIndexes.SqlSessions;
        await sessions.GetService<IMigrator>().MigrateAsync(prior, token);
        var before = await sessions.Database.GetAppliedMigrationsAsync(token);
        await RequireCommandAsync(provider, connection, null, token);
        Assert.Equal(before, await sessions.Database.GetAppliedMigrationsAsync(token));
        await sessions.Database.MigrateAsync(token);
    }

    /// <summary>Exercise a full undispatched window, overflow and cancellation without upgrading or changing the store.</summary>
    private static async Task RequireLimitAsync(ManagedSchemaFixture fixture, PlatformDbContext db)
    {
        var token = fixture.Token;
        db.AddRange(Enumerable.Range(0, Limit).Select(_ => Intent(1)));
        await db.SaveChangesAsync(token);
        var full = await Planner.PlanAsync(fixture.Services, Days, new Clock(), token);
        Assert.Equal(new JournalEstimate(Limit, true, Limit, 0, 0, 0, 0), full.Platform);
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Planner.PlanAsync(fixture.Services, Days, new Clock(), stop.Token));
    }

    /// <summary>Cover a cascade detail, a restricted grant, workflow links, unreviewed labels and both retry directions.</summary>
    private static void SeedPlatform(PlatformDbContext db, Guid shared, Guid across, Guid incoming)
    {
        var candidate = Intent();
        candidate.Id = shared;
        Delivered(db, candidate);
        db.Add(Intent(Cutoff));
        db.Add(Intent());
        var expired = Intent();
        var scheduled = Intent();
        db.AddRange(expired, scheduled, Receipt(AuditJournal.Platform, expired.Id, Now - 1), Receipt(AuditJournal.Platform, scheduled.Id, Now + 1));
        var clone = Intent();
        Delivered(db, clone);
        db.Add(new ApplicationCloneAuditDetail { AuditId = clone.Id, SourceApplicationId = Secret, SourceVersion = Secret });
        var grant = GrantSchemaRows.Add(db);
        db.Add(Receipt(AuditJournal.Platform, grant.Approval.AuditId));
        var deletion = Intent();
        db.AddRange(new ClosedAccountSubject { SubjectId = Secret }, new AccountDeletionJob { SubjectId = Secret, Id = deletion.CorrelationId });
        Delivered(db, deletion);
        var registration = Intent();
        db.Add(new RegistrationRequest { Id = registration.CorrelationId, Recipient = Secret, Envelope = [1] });
        Delivered(db, registration);
        var deployment = Intent();
        deployment.ActorType = Deployment;
        Delivered(db, deployment);
        var progress = Intent();
        progress.TargetType = Job;
        Delivered(db, progress);
        var unknown = Intent();
        unknown.Event = Secret;
        Delivered(db, unknown);
        Delivered(db, Intent(correlation: across));
        Delivered(db, Intent(correlation: incoming));
    }

    /// <summary>A newer browser reference protects an old Platform event. A matching ticket protects its audit independently of the browser ledger.</summary>
    private static void SeedSessions(AdminSessionDbContext db, Guid shared, Guid across, Guid incoming)
    {
        var pending = Browser();
        pending.Id = shared;
        db.AddRange(pending, Receipt(AuditJournal.Browser, shared, Now));
        var linked = Browser();
        linked.CorrelationId = across;
        var logout = Browser();
        logout.Operation = BrowserMutation.Logout;
        foreach (var row in new[] { Browser(), linked, logout })
        {
            db.AddRange(row, Receipt(AuditJournal.Browser, row.Id));
        }
        var boundary = Browser();
        boundary.OccurredAt = Ticks;
        boundary.RelatedCorrelationId = incoming;
        db.Add(boundary);
        var missing = Ticket();
        missing.Id = shared;
        var candidate = Ticket();
        var retained = Ticket();
        retained.Digest = Bound;
        db.AddRange(missing, candidate, retained, Receipt(AuditJournal.Ticket, candidate.Id), Receipt(AuditJournal.Ticket, retained.Id));
        var exact = Ticket();
        exact.OccurredAt = Ticks;
        db.Add(exact);
        db.Add(new AdminSessionTicket
        {
            Digest = Bound,
            Subject = Secret,
            SourceSession = Secret,
            ProtectedTicket = [1],
            AbsoluteExpiresAt = Ticks,
            IdleExpiresAt = Ticks,
            IdleLifetime = 1,
            Revision = 1
        });
    }

    /// <summary>Create an old isolated event unless a specific boundary or correlation is under test.</summary>
    private static SecurityAuditIntent Intent(long time = Cutoff - 1, Guid? correlation = null) => new()
    {
        Event = Event,
        OccurredAt = time,
        ActorType = User,
        TargetType = User,
        ActorId = Secret,
        Outcome = Accepted,
        CorrelationId = correlation ?? Guid.NewGuid()
    };

    /// <summary>Pair the exact Platform key with an acknowledged receipt.</summary>
    private static void Delivered(DbContext db, SecurityAuditIntent row) => db.AddRange(row, Receipt(AuditJournal.Platform, row.Id));

    /// <summary>Keep session times one full tick inside the proposed window.</summary>
    private static BrowserSessionAudit Browser() => new()
    {
        Id = Guid.NewGuid(),
        CorrelationId = Guid.NewGuid(),
        Generation = 1,
        OccurredAt = Ticks - 1,
        Operation = BrowserMutation.Start
    };

    /// <summary>Use a synthetic digest shared by several independent events.</summary>
    private static AdminSessionAudit Ticket() => new()
    {
        Id = Guid.NewGuid(),
        CorrelationId = Guid.NewGuid(),
        Revision = 1,
        OccurredAt = Ticks - 1,
        Digest = Digest,
        Operation = SessionMutation.Renew,
        Outcome = SessionMutationOutcome.Committed
    };

    /// <summary>Represent an outstanding or confirmed local handoff without publishing anything.</summary>
    private static AuditDispatch Receipt(AuditJournal journal, Guid id, long? due = null) => new()
    {
        Journal = journal,
        EventId = id,
        Revision = Guid.NewGuid(),
        Attempts = 1,
        DueAt = due,
        DeliveredAt = due is null ? Cutoff : null
    };

    /// <summary>Exercise the real production entry point with private disposable connections. Only a single aggregate document may leave it.</summary>
    private static async Task RequireCommandAsync(string provider, string connection, Guid? id, CancellationToken token)
    {
        const string Dotnet = "dotnet", Operation = "--Operation", Command = "audit-retention-plan";
        const string Provider = "Database__Provider", Platform = "ConnectionStrings__platform", Sessions = "ConnectionStrings__adminsessions";
        const string DryRun = "dryRun", Period = "days";
        const int DefaultDays = 365;
        var start = new ProcessStartInfo(Dotnet) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        start.ArgumentList.Add(typeof(Planner).Assembly.Location);
        start.ArgumentList.Add(Operation);
        start.ArgumentList.Add(Command);
        start.Environment[Provider] = provider;
        start.Environment[Platform] = connection;
        start.Environment[Sessions] = connection;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(token);
        var error = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.WaitForExitAsync(token);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        if (id is null)
        {
            const string Failed = "Audit retention planning failed. Check read access and both migration histories.";
            Assert.Equal(1, process.ExitCode);
            Assert.True(string.IsNullOrEmpty(await output));
            Assert.True((await error).Trim() == Failed);
            return;
        }
        Assert.Equal(0, process.ExitCode);
        Assert.True(string.IsNullOrEmpty(await error));
        var text = await output;
        Assert.False(text.Contains(Secret) || text.Contains(id.Value.ToString()) || text.Contains(Digest) || text.Contains(connection));
        using var json = JsonDocument.Parse(text);
        Assert.True(json.RootElement.GetProperty(DryRun).GetBoolean());
        Assert.Equal(DefaultDays, json.RootElement.GetProperty(Period).GetInt32());
    }

    private sealed class Clock : TimeProvider
    {
        /// <summary>Provide one fixed second for both stores.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }
}
