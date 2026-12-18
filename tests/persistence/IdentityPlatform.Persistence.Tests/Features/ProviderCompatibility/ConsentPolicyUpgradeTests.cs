using System.Data.Common;
using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Verifies exact application ownership, initial authority and safe downgrade on both real stores.</summary>
public sealed class ConsentPolicyUpgradeTests
{
    internal const string PgSubject = "20261217080017_SubjectRevocation";
    internal const string PgGrants = "20261216123544_OfflineGrants";
    internal const string PgOffline = "20261216102854_OfflineAccessAuthority";
    internal const string PgSuspension = "20261215194725_ConsentSuspension";
    internal const string PgAdministration = "20261215145033_ConsentAdministration";
    internal const string PgMigration = "20261215115215_ExplicitApplicationConsent";
    internal const string SqlSubject = "20261217080022_SubjectRevocation";
    internal const string SqlGrants = "20261216123550_OfflineGrants";
    internal const string SqlOffline = "20261216102858_OfflineAccessAuthority";
    internal const string SqlSuspension = "20261215194730_ConsentSuspension";
    internal const string SqlAdministration = "20261215145039_ConsentAdministration";
    internal const string SqlMigration = "20261215115221_ExplicitApplicationConsent";
    private const string Postgres = "PostgreSql", Sql = "SqlServer", Provider = "Provider";
    private const string Web = "managed-web-v1", Key = "managed-web-key-v1", Machine = "managed-machine-v1", Browser = "managed-browser-v1";
    private const string Table = "ApplicationConsentPolicy", Query = "SELECT * FROM \"platform\".\"ApplicationConsentPolicy\"";
    private const string AuditTable = "ApplicationConsentAudit", Decision = "{}";
    private const string AuditQuery = "SELECT * FROM \"platform\".\"ApplicationConsentAudit\"";
    private const string SuspensionTable = "ConsentSuspension", SuspensionQuery = "SELECT * FROM \"platform\".\"ConsentSuspension\"";
    private const string OfflineTable = "ApplicationOfflinePolicy", OfflineQuery = "SELECT * FROM \"platform\".\"ApplicationOfflinePolicy\"";
    private const string Disabled = "disabled", Enabled = "enabled", PaddedDisabled = "disabled ";
    private const string Explicit = "explicit", Initial = "1", Implicit = "implicit", Padded = "explicit ";
    private const int NextRevision = 2;

    /// <summary>Backfill applies to web registrations only, including disabled and retired rows. A missing decision cannot be reset by rollback.</summary>
    [Theory]
    [InlineData(Postgres, Traits = [Provider, Postgres])]
    [InlineData(Sql, Traits = [Provider, Sql])]
    public async Task Given_MixedRegistrations_When_ConsentIsUpgraded_Then_OnlyWebClientsReceiveExplicitPolicies(string provider)
    {
        var prior = provider == Postgres ? DeviceKeyUpgradeTests.PgPreapproval : DeviceKeyUpgradeTests.SqlPreapproval;
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: prior);
        await using var scope = fixture.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        database.AddRange(ManagedSchemaRows.Policy(), Credentialed(Key, false), Credentialed(Web, true), Credentialed(Machine, false),
            new ApplicationPolicy { ApplicationId = ManagedSchemaRows.Digest(), Profile = Browser, Revision = 1 });
        await database.SaveChangesAsync(token);
        var before = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(null);
        var upgraded = await fixture.SnapshotAsync(provider);
        RequireSame(before, Predecessor(provider, upgraded));
        await fixture.MigrateAsync(prior);
        RequireSame(before, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(null);
        // Recreating a SQL Server table assigns a new object id even when its schema and rows match.
        var recreated = await fixture.SnapshotAsync(provider);
        RequireSame(before, Predecessor(provider, recreated));
        Assert.Equal(upgraded[Query], recreated[Query]);
        var selected = database.Set<ApplicationConsentPolicy>().Where(row => row.ApplicationId == ManagedSchemaRows.ApplicationId);
        foreach (var mode in new[] { Implicit, Padded })
        {
            await Assert.ThrowsAnyAsync<DbException>(() => selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Mode, mode), token));
        }
        await Assert.ThrowsAnyAsync<DbException>(() => selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Revision, NextRevision), token));
        RequireSame(recreated, await fixture.SnapshotAsync(provider));
        await RequireDisabledAsync(fixture, database, provider);
        await RequireSuspensionPreservedAsync(fixture, database, provider);
        await RequireDecisionPreservedAsync(fixture, selected, provider);
        await RequireMissingAsync(fixture, selected, provider, prior);
        await RequireLegacyAsync(fixture, database, provider);
    }

    /// <summary>A populated job prevents rollback before any decision, audit linkage or history can disappear.</summary>
    private static async Task RequireSubjectHistoryAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider)
    {
        var job = new SubjectGrantJob
        {
            Subject = ManagedSchemaRows.Digest(),
            Actor = ManagedSchemaRows.Digest(),
            Approval = Guid.NewGuid(),
            Snapshot = ManagedSchemaRows.Digest(),
            Total = 1,
            Sequence = 1
        };
        var indexed = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(provider == Postgres ? PgSubject : SqlSubject);
        RequireSame(AuditInvestigationIndexes.Predecessor(provider, indexed), await fixture.SnapshotAsync(provider));
        database.Add(job);
        await database.SaveChangesAsync(fixture.Token);
        var before = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(provider == Postgres ? PgGrants : SqlGrants));
        RequireSame(before, await fixture.SnapshotAsync(provider));
        database.Remove(job);
        await database.SaveChangesAsync(fixture.Token);
    }

    /// <summary>Verifies exact initial rows, rejects opt-in or drift and proves that replay cannot silently repair a missing decision.</summary>
    private static async Task RequireDisabledAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider)
    {
        var token = fixture.Token;
        var prior = provider == Postgres ? PgSuspension : SqlSuspension;
        await RequireSubjectHistoryAsync(fixture, database, provider);
        await fixture.MigrateAsync(provider == Postgres ? PgGrants : SqlGrants);
        await RequireUnexpectedPolicyAsync(fixture, database, provider, prior);
        var selected = database.Set<ApplicationOfflinePolicy>().Where(row => row.ApplicationId == ManagedSchemaRows.ApplicationId);
        var before = await fixture.SnapshotAsync(provider);
        foreach (var mode in new[] { Enabled, PaddedDisabled })
        {
            await Assert.ThrowsAnyAsync<DbException>(() => selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Mode, mode), token));
        }
        await Assert.ThrowsAnyAsync<DbException>(() => selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Revision, NextRevision), token));
        RequireSame(before, await fixture.SnapshotAsync(provider));
        await selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Mode, Enabled).SetProperty(row => row.Revision, NextRevision), token);
        var enabled = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(provider == Postgres ? PgOffline : SqlOffline));
        RequireSame(enabled, await fixture.SnapshotAsync(provider));
        await selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Mode, Disabled).SetProperty(row => row.Revision, 1L), token);
        Assert.Equal(1, await selected.ExecuteDeleteAsync(token));
        var missing = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(provider == Postgres ? PgGrants : SqlGrants);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        RequireSame(missing, await fixture.SnapshotAsync(provider));
        database.Add(new ApplicationOfflinePolicy { ApplicationId = ManagedSchemaRows.ApplicationId });
        await database.SaveChangesAsync(token);
        RequireSame(before, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(prior);
        RequireSame(RemoveOffline(provider, before), await fixture.SnapshotAsync(provider));
    }

    /// <summary>Even a syntactically valid disabled policy on an ineligible machine registration prevents destructive rollback.</summary>
    private static async Task RequireUnexpectedPolicyAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider, string prior)
    {
        var machine = await database.Set<ApplicationPolicy>().SingleAsync(row => row.Profile == Machine, fixture.Token);
        var extra = new ApplicationOfflinePolicy { ApplicationId = machine.ApplicationId };
        database.Add(extra);
        await database.SaveChangesAsync(fixture.Token);
        var drift = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        RequireSame(drift, await fixture.SnapshotAsync(provider));
        database.Remove(extra);
        await database.SaveChangesAsync(fixture.Token);
    }

    /// <summary>Restore the exact initial policy only after proving neither replay nor rollback repairs a missing one.</summary>
    private static async Task RequireMissingAsync(ManagedSchemaFixture fixture, IQueryable<ApplicationConsentPolicy> selected, string provider, string prior)
    {
        Assert.Equal(1, await selected.ExecuteDeleteAsync(fixture.Token));
        var missing = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(null);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        RequireSame(missing, await fixture.SnapshotAsync(provider));
    }

    /// <summary>Preserve a real predecessor decision and its witness without inventing a post-revocation sequence.</summary>
    private static async Task RequireLegacyAsync(ManagedSchemaFixture fixture, PlatformDbContext db, string provider)
    {
        var previous = provider == Postgres ? PgAdministration : SqlAdministration;
        var policy = new ApplicationConsentPolicy { ApplicationId = ManagedSchemaRows.ApplicationId };
        db.Add(policy);
        await db.SaveChangesAsync(fixture.Token);
        await fixture.MigrateAsync(previous);
        await SeedHistoryAsync(db, policy, fixture.Token);
        var before = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(null);
        var after = await fixture.SnapshotAsync(provider);
        Assert.Empty(after[SuspensionQuery]);
        RequireSame(before, DeviceKeyUpgradeTests.RemoveMigration(RemoveOffline(provider, after), provider == Postgres ? PgSuspension : SqlSuspension, [SuspensionTable]));
        var saved = await db.Set<ApplicationConsentPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == policy.ApplicationId, fixture.Token);
        var decision = await saved.ReadAsync(db, fixture.Token);
        Assert.NotNull(decision);
        Assert.Equal(0, decision.ApprovedAtRevision);
        Assert.Equal(policy.Fingerprint(), saved.Fingerprint());
        await fixture.MigrateAsync(null);
        RequireSame(after, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(provider == Postgres ? PgSuspension : SqlSuspension);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(previous));
        RequireSame(RemoveOffline(provider, after), await fixture.SnapshotAsync(provider));
    }

    /// <summary>Write the exact historical JSON shape without the later optional property, plus the independently stored audit digest.</summary>
    private static async Task SeedHistoryAsync(PlatformDbContext db, ApplicationConsentPolicy policy, CancellationToken token)
    {
        const string Designated = "ApplicationFirstPartyDesignated", Actor = "User", Target = "Application", Accepted = "Accepted";
        var client = await db.Set<ApplicationPolicy>().SingleAsync(row => row.ApplicationId == policy.ApplicationId, token);
        client.Revision = NextRevision;
        var audit = new SecurityAuditIntent
        {
            ActorType = Actor,
            ActorId = ManagedSchemaRows.Digest(),
            TargetType = Target,
            TargetId = client.ApplicationId,
            Event = Designated,
            Outcome = Accepted,
            OccurredAt = client.ObservedAt
        };
        policy.Revision = NextRevision;
        policy.Mode = ConsentRules.FirstParty;
        policy.Decision = JsonSerializer.Serialize(new
        {
            AuditId = audit.Id,
            RegistrationRevision = client.Revision,
            client.CredentialRevision,
            Registration = ManagedSchemaRows.Digest(),
            Accounts = Array.Empty<ApprovedAccount>()
        });
        db.AddRange(audit, new ApplicationConsentAudit
        {
            AuditId = audit.Id,
            Reason = ApplicationLifecycleReason.Configuration,
            Revision = policy.Revision,
            Digest = policy.Fingerprint()
        });
        await db.SaveChangesAsync(token);
    }

    /// <summary>Do not allow rollback to silently restore a previously revoked account.</summary>
    private static async Task RequireSuspensionPreservedAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider)
    {
        var marker = new ConsentSuspension
        {
            Subject = ManagedSchemaRows.Digest(),
            Through = NextRevision
        };
        database.Add(marker);
        await database.SaveChangesAsync(fixture.Token);
        var changed = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(provider == Postgres ? PgAdministration : SqlAdministration));
        RequireSame(changed, await fixture.SnapshotAsync(provider));
        database.Remove(marker);
        await database.SaveChangesAsync(fixture.Token);
    }

    /// <summary>Even a damaged decision without its audit witness must prevent a destructive downgrade.</summary>
    private static async Task RequireDecisionPreservedAsync(ManagedSchemaFixture fixture, IQueryable<ApplicationConsentPolicy> selected, string provider)
    {
        await selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Revision, NextRevision).SetProperty(row => row.Decision, Decision), fixture.Token);
        var changed = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(provider == Postgres ? PgMigration : SqlMigration));
        RequireSame(changed, await fixture.SnapshotAsync(provider));
        await selected.ExecuteUpdateAsync(update => update.SetProperty(row => row.Revision, 1L).SetProperty(row => row.Decision, (string?)null), fixture.Token);
    }

    /// <summary>Creates distinct lifecycle states with valid predecessor credentials and no synthetic native trust.</summary>
    private static ApplicationPolicy Credentialed(string profile, bool retired)
    {
        var policy = ManagedSchemaRows.Policy();
        policy.ApplicationId = ManagedSchemaRows.Digest();
        policy.Profile = profile;
        policy.Retired = retired;
        policy.Enabled = false;
        return policy;
    }

    /// <summary>Compare every added row with independent physical registration fields before projecting the predecessor.</summary>
    internal static Dictionary<string, string[]> Predecessor(string provider, Dictionary<string, string[]> source)
    {
        if (!source.TryGetValue(Query, out var rows))
        {
            return source;
        }
        if (source.ContainsKey(OfflineQuery))
        {
            source = RemoveOffline(provider, source);
        }
        if (source.ContainsKey(SuspensionQuery))
        {
            source = DeviceKeyUpgradeTests.RemoveMigration(source, provider == Postgres ? PgSuspension : SqlSuspension, [SuspensionTable]);
        }
        var latest = source.ContainsKey(AuditQuery);
        if (latest)
        {
            source = DeviceKeyUpgradeTests.RemoveMigration(source, provider == Postgres ? PgAdministration : SqlAdministration, [AuditTable]);
        }
        var expected = source[ManagedApplicationUpgradeWitness.PolicyQuery].Select(row => JsonSerializer.Deserialize<string[]>(row)!)
            .Where(fields => fields[1] is Web or Key)
            .Select(fields => JsonSerializer.Serialize(latest ? new[] { fields[0], Explicit, Initial, null } : new[] { fields[0], Explicit, Initial })).Order(StringComparer.Ordinal);
        Assert.Equal(DatabaseSnapshot.Fingerprint(expected), DatabaseSnapshot.Fingerprint(rows));
        var verified = new Dictionary<string, string[]>(source, StringComparer.Ordinal) { [Query] = [] };
        return DeviceKeyUpgradeTests.RemoveMigration(verified, provider == Postgres ? PgMigration : SqlMigration, [Table]);
    }

    /// <summary>Derives expected offline defaults from the independent lifecycle data before removing the verified schema delta.</summary>
    private static Dictionary<string, string[]> RemoveOffline(string provider, Dictionary<string, string[]> source)
    {
        const string jobs = "SELECT * FROM \"platform\".\"SubjectGrantJob\"";
        if (source.ContainsKey(jobs))
        {
            source = AuditInvestigationIndexes.Predecessor(provider, source);
            source = DeviceKeyUpgradeTests.RemoveMigration(source, provider == Postgres ? PgSubject : SqlSubject,
                [nameof(SubjectGrantJob), nameof(SubjectGrantApproval), nameof(SubjectGrantTarget)]);
        }
        const string sessions = "OfflineSession";
        const string sessionQuery = "SELECT * FROM \"platform\".\"OfflineSession\"";
        if (source.ContainsKey(sessionQuery))
        {
            source = DeviceKeyUpgradeTests.RemoveMigration(source, provider == Postgres ? PgGrants : SqlGrants, [sessions]);
        }
        var expected = source[ManagedApplicationUpgradeWitness.PolicyQuery].Select(row => JsonSerializer.Deserialize<string[]>(row)!)
            .Where(fields => fields[1] is Web or Key)
            .Select(fields => JsonSerializer.Serialize(new[] { fields[0], Disabled, Initial })).Order(StringComparer.Ordinal);
        Assert.Equal(DatabaseSnapshot.Fingerprint(expected), DatabaseSnapshot.Fingerprint(source[OfflineQuery]));
        var verified = new Dictionary<string, string[]>(source, StringComparer.Ordinal) { [OfflineQuery] = [] };
        return DeviceKeyUpgradeTests.RemoveMigration(verified, provider == Postgres ? PgOffline : SqlOffline, [OfflineTable]);
    }

    /// <summary>Checks the entire catalog and every row without disclosing fixture contents.</summary>
    internal static void RequireSame(Dictionary<string, string[]> expected, Dictionary<string, string[]> actual)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach (var (query, rows) in expected)
        {
            Assert.Equal(DatabaseSnapshot.Fingerprint(rows), DatabaseSnapshot.Fingerprint(actual[query]));
        }
    }
}
