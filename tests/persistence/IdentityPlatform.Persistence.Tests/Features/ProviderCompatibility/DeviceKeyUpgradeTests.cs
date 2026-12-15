using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercises the retained device cadence, pinned key revision and cross-revision assertion uniqueness on the actual provider.</summary>
public sealed class DeviceKeyUpgradeTests
{
    private const string Postgres = "PostgreSql";
    private const string Sql = "SqlServer";
    private const string Provider = "Provider";
    private const string Device = "managed-device-v1";
    private const string Key = "managed-machine-key-v1";
    private const string Schema = "platform";
    private const string First = "first";
    private const string Second = "second";
    private const string NativeEntry = "synthetic-native-token-entry";
    private const string Jti = "unique_assertion_id";
    private const int Bits = 3072;
    private const long Start = 1000;
    private const long Deadline = 1600;
    private const long SecondRevision = 2;
    private const long Slow = 1002;
    private const long OnTime = 1012;
    private const long AssertionExpiry = 1050;
    private static readonly string[] Tables = ["DevicePollingWindow", "ApplicationKeyApproval", "ApplicationAssertionUse"];
    internal const string PgMigration = "20261128003643_ManagedDevicePollingAndClientKeys";
    internal const string SqlMigration = "20261128003647_ManagedDevicePollingAndClientKeys";
    internal const string PostgresKeyAudit = "20261128214721_ManagedKeyAuditRevision";
    internal const string SqlKeyAudit = "20261128214726_ManagedKeyAuditRevision";
    internal const string PgPreapproval = "20261215074026_ConsentPreapprovalPermission";
    internal const string PgConsent = "20261214131734_RememberedConsent";
    internal const string PgPasskeys = "20261213010708_AdministratorPasskeys";
    internal const string PgSelfService = "20261212183221_SelfServiceReset";
    internal const string PgRegistration = "20261212032248_OptionalPublicRegistration";
    internal const string SqlPreapproval = "20261215074031_ConsentPreapprovalPermission";
    internal const string SqlConsent = "20261214131759_RememberedConsent";
    internal const string SqlPasskeys = "20261213010713_AdministratorPasskeys";
    internal const string SqlSelfService = "20261212183226_SelfServiceReset";
    internal const string SqlRegistration = "20261212032251_OptionalPublicRegistration";
    internal const string PgDeletion = "20261210114329_ControlledAccountDeletion";
    internal const string SqlDeletion = "20261210114334_ControlledAccountDeletion";
    internal const string PgRecovery = "20261206193220_OrdinaryAccountRecovery", SqlRecovery = "20261206193224_OrdinaryAccountRecovery";
    internal const string PgPermissions = "20261208202147_GovernedRolePermissions", SqlPermissions = "20261208202151_GovernedRolePermissions";
    private const string KeyAuditTable = "ApplicationKeyAuditDetail";
    private const string Read = "SELECT * FROM";
    private const string TablePrefix = "SELECT * FROM \"platform\".\"";

    /// <summary>Verifies a clean empty round trip and prevents a populated downgrade after real provider state transitions.</summary>
    [Theory]
    [InlineData(Postgres, Traits = [Provider, Postgres])]
    [InlineData(Sql, Traits = [Provider, Sql])]
    public async Task Given_DeviceAndKeyState_When_UpgradingAndRotating_Then_TheCadenceAndUsedAssertionSurvive(string provider)
    {
        await RequireDeviceUpgradeAsync(provider);
        await RequireKeyAuditAsync(provider);
        await RolePermissionUpgradeEvidence.RequireAsync(provider);
        await AccountDeletionUpgradeEvidence.RequireAsync(provider);
        await OrdinarySessionUpgradeEvidence.RequireAsync(provider);
    }

    /// <summary>Checks retained native device and replay rows across the published human-verification schema and the key-audit upgrade.</summary>
    private static async Task RequireDeviceUpgradeAsync(string provider)
    {
        var previous = provider == Postgres ? BrowserOriginUpgradeTests.PostgresMigration : BrowserOriginUpgradeTests.SqlMigration;
        var human = provider == Postgres ? DeviceHumanSchemaWitness.PgMigration : DeviceHumanSchemaWitness.SqlMigration;
        var clock = new NativeConsumptionClock();
        clock.Freeze();
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: previous, protocolClock: clock, configure: NativeDevicePollEvidence.Configure);
        var before = await fixture.SnapshotAsync(provider);
        await fixture.MigrateAsync(null);
        RequireEqual(before, Predecessor(provider, await fixture.SnapshotAsync(provider)));
        await fixture.MigrateAsync(previous);
        RequireEqual(before, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(human);
        await RequirePollingAsync(fixture);
        await RequireKeysAsync(fixture);
        // Exercise today's native cleanup on its matching schema, then verify every retained device row on the historical schema.
        await fixture.MigrateAsync(null);
        await NativeDevicePollEvidence.RequireAsync(fixture);
        var current = RemoveKeyAudit(provider, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(human);
        var bound = await fixture.SnapshotAsync(provider);
        RequireEqual(current, bound);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(provider == Postgres ? PgMigration : SqlMigration));
        RequireEqual(bound, await fixture.SnapshotAsync(provider));
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(previous));
        RequireEqual(bound, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(null);
        RequireEqual(bound, RemoveKeyAudit(provider, await fixture.SnapshotAsync(provider)));
        await fixture.MigrateAsync(human);
        RequireEqual(bound, await fixture.SnapshotAsync(provider));
    }

    /// <summary>Requires durable key rotation, replay prevention and a refused downgrade of retained audit rows on a fresh issuer clock.</summary>
    private static async Task RequireKeyAuditAsync(string provider)
    {
        var human = provider == Postgres ? DeviceHumanSchemaWitness.PgMigration : DeviceHumanSchemaWitness.SqlMigration;
        var clock = new NativeConsumptionClock();
        clock.Freeze();
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, protocolClock: clock, configure: ManagedKeyAssertionEvidence.Configure);
        await fixture.MigrateAsync(provider == Postgres ? PostgresKeyAudit : SqlKeyAudit);
        await ManagedKeyAssertionEvidence.RequireAsync(fixture);
        var bound = await fixture.SnapshotAsync(provider);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(human));
        RequireEqual(bound, await fixture.SnapshotAsync(provider));
        await fixture.MigrateAsync(null);
        RequireEqual(bound, RemoveRecovery(provider, await fixture.SnapshotAsync(provider)));
    }

    /// <summary>Checks persisted backoff including competing poll writers, exact interval equality and ten-minute expiry.</summary>
    private static async Task RequirePollingAsync(ManagedSchemaFixture fixture)
    {
        await using var first = fixture.Scope();
        var database = first.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = ManagedSchemaRows.Digest();
        var policy = new ApplicationPolicy { ApplicationId = id, Profile = Device, Revision = 1 };
        database.Add(policy);
        var window = DevicePollingWindow.Start(NativeEntry, policy, Start);
        database.Add(window);
        await database.SaveChangesAsync(fixture.Token);
        await using var second = fixture.Scope();
        var other = second.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var stale = await other.Set<DevicePollingWindow>().SingleAsync(fixture.Token);
        Assert.Equal(DevicePollResult.Unavailable, window.Poll(new ApplicationPolicy { ApplicationId = id, Profile = Device, Revision = SecondRevision }, Slow));
        Assert.Equal(DevicePollResult.SlowDown, window.Poll(policy, Slow));
        await database.SaveChangesAsync(fixture.Token);
        Assert.Equal(DevicePollResult.SlowDown, stale.Poll(policy, Slow));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => other.SaveChangesAsync(fixture.Token));
        await other.Entry(stale).ReloadAsync(fixture.Token);
        Assert.Equal(OnTime, stale.NextPollAt);
        Assert.Equal(DevicePollResult.Unavailable, stale.Poll(policy, Start));
        Assert.Equal(DevicePollResult.Admitted, stale.Poll(policy, OnTime));
        await other.SaveChangesAsync(fixture.Token);
        Assert.Equal(DevicePollResult.Expired, stale.Poll(policy, Deadline));
        await other.SaveChangesAsync(fixture.Token);
        await database.Entry(window).ReloadAsync(fixture.Token);
        Assert.Equal(DevicePollResult.Unavailable, window.Poll(policy, OnTime));
    }

    /// <summary>Exercises actual RSA public metadata and native key thumbprints with a duplicate assertion after replacement.</summary>
    private static async Task RequireKeysAsync(ManagedSchemaFixture fixture)
    {
        await using var first = fixture.Scope();
        var database = first.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var policy = new ApplicationPolicy
        {
            ApplicationId = ManagedSchemaRows.Digest(),
            Profile = Key,
            Revision = 1,
            CredentialRevision = 1,
            CredentialIssuedAt = Start,
            CredentialExpiresAt = Deadline,
            ObservedAt = Start
        };
        var original = PublicKey(First);
        var replacement = PublicKey(Second);
        var approval = ApplicationKeyApproval.Create(policy, original);
        database.Add(policy);
        database.Add(approval);
        Assert.Null(ApplicationAssertionUse.FromValidated(policy, approval, original, replacement.CreateNativeKey(), Jti, Start, AssertionExpiry, null, Start));
        database.Add(Use(policy, approval, original));
        await database.SaveChangesAsync(fixture.Token);
        policy.Revision = policy.CredentialRevision = SecondRevision;
        RequireDifferentMaterial(policy, approval, original);
        approval.Replace(policy, replacement);
        Assert.False(approval.Matches(policy, original, original.CreateNativeKey(), Start));
        Assert.True(approval.Matches(policy, replacement, replacement.CreateNativeKey(), Start));
        Assert.False(approval.Matches(policy, replacement, replacement.CreateNativeKey(), Deadline));
        await database.SaveChangesAsync(fixture.Token);
        await using var second = fixture.Scope();
        var other = second.ServiceProvider.GetRequiredService<PlatformDbContext>();
        other.Add(Use(policy, approval, replacement));
        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync(fixture.Token));
    }

    /// <summary>Re-labeling the same public RSA key cannot advance the credential revision.</summary>
    private static void RequireDifferentMaterial(ApplicationPolicy policy, ApplicationKeyApproval approval, AdministratorPublicKey original)
    {
        var alias = original.CreateNativeKey();
        alias.Kid = Second;
        var relabeled = AdministratorPublicKey.Parse(JsonSerializer.Serialize(new
        {
            kty = alias.Kty,
            kid = alias.Kid,
            alg = alias.Alg,
            use = alias.Use,
            n = alias.N,
            e = alias.E
        }));
        Assert.Throws<InvalidOperationException>(() => approval.Replace(policy, relabeled!));
    }

    /// <summary>Creates replay state using the synthetic matching public key without exposing private RSA parameters.</summary>
    private static ApplicationAssertionUse Use(ApplicationPolicy policy, ApplicationKeyApproval approval, AdministratorPublicKey key) =>
        ApplicationAssertionUse.FromValidated(policy, approval, key, key.CreateNativeKey(), Jti, Start, AssertionExpiry, null, Start)!;

    /// <summary>Generates a fresh public-only JWK using the native RSA implementation for each synthetic revision.</summary>
    private static AdministratorPublicKey PublicKey(string id)
    {
        using var rsa = RSA.Create(Bits);
        var key = rsa.ExportParameters(false);
        const string rsaType = "RSA";
        const string use = "sig";
        return AdministratorPublicKey.Parse(JsonSerializer.Serialize(new
        {
            kty = rsaType,
            kid = id,
            alg = SecurityAlgorithms.RsaSha256,
            use,
            n = Base64UrlEncoder.Encode(key.Modulus!),
            e = Base64UrlEncoder.Encode(key.Exponent!)
        }))!;
    }

    /// <summary>Tests whether the latest relation exists before projecting a predecessor snapshot.</summary>
    internal static bool Present(Dictionary<string, string[]> source) => source.ContainsKey(TablePrefix + Tables[0] + '"');

    /// <summary>Removes only the three known empty tables and the one actual history row from a current snapshot.</summary>
    internal static Dictionary<string, string[]> Predecessor(string provider, Dictionary<string, string[]> source)
    {
        if (source.ContainsKey(TablePrefix + KeyAuditTable + '"'))
        {
            source = RemoveKeyAudit(provider, source);
        }
        return RemoveMigration(DeviceHumanSchemaWitness.Predecessor(provider, source), provider == Postgres ? PgMigration : SqlMigration, Tables);
    }

    /// <summary>Projects the immediately preceding human-verification schema only while the newer audit table is still empty.</summary>
    private static Dictionary<string, string[]> RemoveKeyAudit(string provider, Dictionary<string, string[]> source)
    {
        return RemoveMigration(RemoveRecovery(provider, source), provider == Postgres ? PostgresKeyAudit : SqlKeyAudit, [KeyAuditTable]);
    }

    /// <summary>Checks the added nullable column and every retained one-time interaction before projecting the previous schema.</summary>
    private static Dictionary<string, string[]> ConsentPredecessor(string provider, Dictionary<string, string[]> source)
    {
        const string Human = "ManagedLoginInteraction", Consent = "ConsentAuthorizationId";
        const string PgType = "character varying", SqlType = "nvarchar";
        const string Optional = "YES", IdentifierLength = "400";
        const int Name = 5, Nullable = 8, Type = 9, Length = 10;
        var migration = provider == Postgres ? PgConsent : SqlConsent;
        if (!source[AdministratorUpgradeWitness.PlatformHistory].Any(row => Parts(row)[0] == migration))
        {
            return source;
        }
        var result = RemoveMigration(source, migration, []);
        var columns = source[DatabaseSnapshot.Columns];
        var added = Assert.Single(columns, row => Parts(row) is [Schema, Human, ..] cells && cells[Name] == Consent);
        var fields = Parts(added);
        Assert.Equal(Optional, fields[Nullable]);
        Assert.Equal(provider == Postgres ? PgType : SqlType, fields[Type]);
        Assert.Equal(IdentifierLength, fields[Length]);
        result[DatabaseSnapshot.Columns] = columns.Except([added]).ToArray();
        var query = TablePrefix + Human + '"';
        result[query] = source[query].Select(row =>
        {
            var values = Parts(row);
            Assert.Null(values[^1]);
            return JsonSerializer.Serialize(values[..^1]);
        }).Order(StringComparer.Ordinal).ToArray();
        return result;
    }

    /// <summary>Requires the exact physical session constraint change and the empty protected-key table on upgrade.</summary>
    private static Dictionary<string, string[]> RemovePasskeys(string provider, Dictionary<string, string[]> source, string table)
    {
        const string Resource = "AdministratorPasskeyChecks", Constraint = "CK_AdministratorSession_State";
        const int Catalog = 2;
        var result = RemoveMigration(source, provider == Postgres ? PgPasskeys : SqlPasskeys, [table]);
        var checks = provider == Postgres ? MigrationCompatibilityTests.PostgresChecks : MigrationCompatibilityTests.SqlChecks;
        var column = Assert.Single(source[checks], row => Parts(row).Contains(Constraint));
        using var resource = typeof(DeviceKeyUpgradeTests).Assembly.GetManifestResourceStream(Resource)!;
        var delta = JsonSerializer.Deserialize<Dictionary<string, ProfileStorageWitness.Change>>(resource)![provider];
        result[checks] = ProfileStorageWitness.Restore(result[checks], delta, Parts(column)[Catalog]!);
        return result;
    }

    /// <summary>Projects the predecessor only after checking the new recovery table is empty and its history is exact.</summary>
    private static Dictionary<string, string[]> RemoveRecovery(string provider, Dictionary<string, string[]> source)
    {
        const string Intent = "RolePermissionIntent", Detail = "RolePermissionAuditDetail", Recovery = "RecoveryRequest";
        const string Subject = "ClosedAccountSubject", Job = "AccountDeletionJob";
        const int WindowCount = 2;
        const string First = "1", Second = "2", Empty = "0";
        const string Requests = "RegistrationRequest", Windows = "RegistrationWindow";
        const string Passkey = "AdministratorPasskey";
        source = ConsentPolicyUpgradeTests.Predecessor(provider, source);
        var permission = provider == Postgres ? PgPreapproval : SqlPreapproval;
        if (source[AdministratorUpgradeWitness.PlatformHistory].Any(row => Parts(row)[0] == permission))
        {
            source = RemoveMigration(source, permission, []);
        }
        source = ConsentPredecessor(provider, source);
        if (source.ContainsKey(TablePrefix + Passkey + '"'))
        {
            source = RemovePasskeys(provider, source, Passkey);
        }
        var windowRows = TablePrefix + Windows + '"';
        if (source.TryGetValue(windowRows, out var budgets))
        {
            const string Cooldown = "ResetCooldown", Third = "3", Fourth = "4";
            if (source.ContainsKey(TablePrefix + Cooldown + '"'))
            {
                source = RemoveMigration(source, provider == Postgres ? PgSelfService : SqlSelfService, [Cooldown]);
                Assert.Contains(budgets, row => Parts(row) is [Third, Empty, Empty]);
                Assert.Contains(budgets, row => Parts(row) is [Fourth, Empty, Empty]);
                budgets = budgets.Where(row => Parts(row) is not ([Third, Empty, Empty] or [Fourth, Empty, Empty])).ToArray();
            }
            Assert.Equal(WindowCount, budgets.Length);
            Assert.Contains(budgets, row => Parts(row) is [First, Empty, Empty]);
            Assert.Contains(budgets, row => Parts(row) is [Second, Empty, Empty]);
            source = new Dictionary<string, string[]>(source, StringComparer.Ordinal) { [windowRows] = [] };
            source = RemoveMigration(source, provider == Postgres ? PgRegistration : SqlRegistration, [Requests, Windows]);
        }
        source = OrdinarySessionSchemaWitness.Predecessor(provider, source);
        if (source.ContainsKey(TablePrefix + Subject + '"'))
        {
            source = RemoveMigration(source, provider == Postgres ? PgDeletion : SqlDeletion, [Subject, Job]);
        }
        if (source.ContainsKey(TablePrefix + Intent + '"'))
        {
            source = RemoveMigration(source, provider == Postgres ? PgPermissions : SqlPermissions, [Intent, Detail]);
        }
        return source.ContainsKey(TablePrefix + Recovery + '"') ? RemoveMigration(source, provider == Postgres ? PgRecovery : SqlRecovery, [Recovery]) : source;
    }

    /// <summary>Checks exact history growth and requires every removed table to be empty before comparing earlier rows.</summary>
    internal static Dictionary<string, string[]> RemoveMigration(Dictionary<string, string[]> source, string migration, string[] tables)
    {
        var result = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (query, rows) in source)
        {
            if (tables.Any(table => query == TablePrefix + table + '"'))
            {
                Assert.Empty(rows);
                continue;
            }
            result[query] = query == AdministratorUpgradeWitness.PlatformHistory ? rows.Where(row => Parts(row)[0] != migration).ToArray() :
                query.StartsWith(Read, StringComparison.Ordinal) ? rows : rows.Where(row => Parts(row) is not [Schema, var name, ..] || !tables.Contains(name)).ToArray();
        }
        BrowserAuditMigrationRows.RequireHistory(result[AdministratorUpgradeWitness.PlatformHistory], source[AdministratorUpgradeWitness.PlatformHistory], migration);
        return result;
    }

    /// <summary>Compares every captured predecessor schema and data fingerprint.</summary>
    private static void RequireEqual(Dictionary<string, string[]> expected, Dictionary<string, string[]> actual)
    {
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), actual.Keys.Order(StringComparer.Ordinal));
        foreach (var (query, rows) in expected)
        {
            Assert.Equal(DatabaseSnapshot.Fingerprint(rows), DatabaseSnapshot.Fingerprint(actual[query]));
        }
    }

    /// <summary>Reads independently captured physical metadata.</summary>
    private static string?[] Parts(string row) => JsonSerializer.Deserialize<string?[]>(row)!;
}
