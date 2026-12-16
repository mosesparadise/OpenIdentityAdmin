using System.Data.Common;
using System.Security.Claims;
using IdentityPlatform.Administrator.Tests.Features.Bootstrap;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Features.Bootstrap.Initialize;
using IdentityPlatform.Migrator.Features.Database.LocalRoles;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IdentityPlatform.Administrator.Tests.Fixtures;

/// <summary>Creates populated version-one through version-three installations on their respective predecessor schemas.</summary>
internal static class HistoricalBootstrap
{
    private const string PostgreSql = "PostgreSql", LastPostgres = "20261208202147_GovernedRolePermissions", LastSql = "20261208202151_GovernedRolePermissions";
    private const string Password = "Password", Initialized = "administrator-initialization", Operator = "deployment-operator", Target = "user";
    private const string Pending = "enrollment-pending", OperatorReference = "synthetic-operator";
    internal const int DeletionBundleVersion = 2;
    private const int OriginalVersion = 1, PreapprovalVersion = 3, OfflineVersion = 4;
    private const string OfflinePredecessor = "_ConsentSuspension", Preapprove = "applications.preapprove";
    private const string OfflineDowngrade = "A newer bootstrap receipt prevents offline downgrade";
    private const string PermissionSuffix = "_ConsentPreapprovalPermission", ConsentSuffix = "_RememberedConsent", DeleteUsers = "users.delete";
    private const string PreapprovalDowngrade = "A newer bootstrap receipt prevents preapproval downgrade";
    private const string DowngradeRejected = "Account deletion evidence or a newer bootstrap receipt prevents downgrade";
    private const string ControlledDeletion = "_ControlledAccountDeletion", OrdinarySession = "_OrdinaryIssuerSession";
    private const string PostgreSqlRaised = "P0001";
    private const int SqlServerRaised = 51000;

    /// <summary>Seeds the original catalogue, native identity, audit and receipt before upgrading to the schema used by the current journey services.</summary>
    internal static async Task InitializeAsync(BootstrapDatabase lease, string provider, CancellationToken token, int version = OriginalVersion)
    {
        await using var scope = lease.Administrator.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<PlatformDbContext>();
        var target = version switch
        {
            OriginalVersion => provider == PostgreSql ? LastPostgres : LastSql,
            DeletionBundleVersion => BeforePreapproval(db),
            PreapprovalVersion => BeforeOffline(db),
            _ => throw new ArgumentOutOfRangeException(nameof(version))
        };
        await db.GetService<IMigrator>().MigrateAsync(target, token);
        await using (var transaction = await db.Database.BeginTransactionAsync(token))
        {
            var governance = await db.Set<AdministratorGovernance>().SingleAsync(token);
            Assert.False(governance.BootstrapConsumed);
            Assert.False(await db.Set<AdministratorBootstrapReceipt>().AnyAsync(token));
            var user = await CreateIdentityAsync(db, services, lease, version);
            governance.BootstrapConsumed = true;
            governance.Revision++;
            AddBootstrapEvidence(db, lease, user, version);
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        db.ChangeTracker.Clear();
        await db.Database.MigrateAsync(token);
        await ProvisionAsync(lease, db, token);
        var receipt = await db.Set<AdministratorBootstrapReceipt>().AsNoTracking().SingleAsync(token);
        Assert.Equal(version, receipt.BundleVersion);
        Assert.Equal(lease.OperationId, receipt.OperationId);
        var current = await BootstrapSnapshot.SnapshotAsync(lease);
        Assert.Equal(BootstrapOutcome.AlreadyInitialized, await lease.InitializeAsync(token));
        Assert.True(current == await BootstrapSnapshot.SnapshotAsync(lease));
        await BootstrapBundles.RequireCurrentCatalogueAsync(db);
    }

    /// <summary>Names the last platform schema compatible with the deletion permission bundle.</summary>
    private static string BeforePreapproval(PlatformDbContext db) =>
        db.Database.GetMigrations().Single(name => name.EndsWith(ConsentSuffix, StringComparison.Ordinal));

    /// <summary>Uses the native predecessor stores for the credential, original permission claims and platform role membership.</summary>
    private static async Task<PlatformUser> CreateIdentityAsync(PlatformDbContext db, IServiceProvider services, BootstrapDatabase lease, int version)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var bundles = BootstrapBundles.VersionOne();
        if (version >= DeletionBundleVersion)
        {
            bundles[BootstrapBundles.PlatformAdministrator] += ' ' + DeleteUsers;
        }
        if (version == PreapprovalVersion)
        {
            bundles[BootstrapBundles.PlatformAdministrator] += ' ' + Preapprove;
        }
        foreach (var (name, permissions) in bundles)
        {
            var role = new IdentityRole(name);
            BootstrapEvidence.Require(await roles.CreateAsync(role));
            foreach (var permission in permissions.Split(' '))
            {
                BootstrapEvidence.Require(await roles.AddClaimAsync(role, new Claim(BootstrapBundles.PermissionClaimType, permission)));
            }
        }
        using var store = new UserStore<PlatformUser>(db);
        using var users = ActivatorUtilities.CreateInstance<UserManager<PlatformUser>>(services, store);
        var user = new PlatformUser { UserName = lease.Username, IsEnabled = false, LockoutEnabled = true };
        BootstrapEvidence.Require(await users.CreateAsync(user, lease.Password));
        BootstrapEvidence.Require(await users.AddToRoleAsync(user, BootstrapBundles.PlatformAdministrator));
        return user;
    }

    /// <summary>Writes the original receipt exactly once and stages its inert account and initialization audit in the same transaction.</summary>
    private static void AddBootstrapEvidence(PlatformDbContext db, BootstrapDatabase lease, PlatformUser user, int version)
    {
        var completed = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        db.Add(new AdministratorEnrollment { UserId = user.Id });
        db.Add(new AdministratorAuthentication { UserId = user.Id });
        db.Add(new AdministratorBootstrapReceipt
        {
            OperationId = lease.OperationId,
            OriginalNormalizedUserName = user.NormalizedUserName!,
            UserId = user.Id,
            BundleVersion = version,
            CompletedAt = completed
        });
        db.Add(new SecurityAuditIntent
        {
            Event = Initialized,
            ActorType = Operator,
            ActorId = OperatorReference,
            TargetType = Target,
            TargetId = user.Id,
            Outcome = Pending,
            CorrelationId = lease.OperationId,
            OccurredAt = completed
        });
    }

    /// <summary>Identifies the last schema readable by the consent-only binary.</summary>
    private static string BeforeOffline(PlatformDbContext db) =>
        db.Database.GetMigrations().Single(name => name.EndsWith(OfflinePredecessor, StringComparison.Ordinal));

    /// <summary>Exercises a real version-three receipt, upgrades, reconciles, then verifies its original downgrade boundary.</summary>
    internal static async Task RequirePreapprovalUpgradeAsync(BootstrapDatabase lease, string provider, CancellationToken token)
    {
        await InitializeAsync(lease, provider, token, PreapprovalVersion);
        await RequirePreapprovalDowngradeRejectedAsync(lease, token);
    }

    /// <summary>Refuses a rollback that would strand a current receipt and preserves all bootstrap records.</summary>
    internal static async Task RequireOfflineDowngradeRejectedAsync(BootstrapDatabase lease, CancellationToken token)
    {
        await using var scope = lease.Administrator.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        const string authority = "_OfflineAccessAuthority";
        await db.GetService<IMigrator>().MigrateAsync(db.Database.GetMigrations().Single(name => name.EndsWith(authority, StringComparison.Ordinal)), token);
        Assert.Equal(OfflineVersion, await db.Set<AdministratorBootstrapReceipt>().Select(value => value.BundleVersion).SingleAsync(token));
        var before = await BootstrapSnapshot.SnapshotAsync(lease);
        var history = await db.Database.GetAppliedMigrationsAsync(token);
        var error = await Assert.ThrowsAnyAsync<DbException>(() => db.GetService<IMigrator>().MigrateAsync(BeforeOffline(db), token));
        Assert.True(error is PostgresException { SqlState: PostgreSqlRaised, MessageText: OfflineDowngrade } ||
            error is SqlException { Number: SqlServerRaised, Message: OfflineDowngrade });
        Assert.Equal(history, await db.Database.GetAppliedMigrationsAsync(token));
        Assert.True(before == await BootstrapSnapshot.SnapshotAsync(lease));
    }

    /// <summary>Protects version-three installations against rollback to a binary that cannot read their receipt.</summary>
    private static async Task RequirePreapprovalDowngradeRejectedAsync(BootstrapDatabase lease, CancellationToken token)
    {
        await using var scope = lease.Administrator.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(PreapprovalVersion, await db.Set<AdministratorBootstrapReceipt>().Select(value => value.BundleVersion).SingleAsync(token));
        var permission = db.Database.GetMigrations().Single(name => name.EndsWith(PermissionSuffix, StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(permission, token);
        var before = await BootstrapSnapshot.SnapshotAsync(lease);
        var history = await db.Database.GetAppliedMigrationsAsync(token);
        var error = await Assert.ThrowsAnyAsync<DbException>(() => db.GetService<IMigrator>().MigrateAsync(BeforePreapproval(db), token));
        Assert.True(error is PostgresException { SqlState: PostgreSqlRaised, MessageText: PreapprovalDowngrade } ||
            error is SqlException { Number: SqlServerRaised, Message: PreapprovalDowngrade });
        Assert.Equal(history, await db.Database.GetAppliedMigrationsAsync(token));
        Assert.True(before == await BootstrapSnapshot.SnapshotAsync(lease));
    }

    /// <summary>Proves the newer receipt alone prevents the downgrade and that rejected DDL preserves native security state and migration history.</summary>
    internal static async Task RequireDeletionDowngradeRejectedAsync(BootstrapDatabase lease, string provider, CancellationToken token)
    {
        await using var scope = lease.Administrator.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.GetService<IMigrator>().MigrateAsync(BeforePreapproval(db), token);
        db.ChangeTracker.Clear();
        Assert.Equal(DeletionBundleVersion, await db.Set<AdministratorBootstrapReceipt>().Select(receipt => receipt.BundleVersion).SingleAsync(token));
        Assert.False(await db.Set<ClosedAccountSubject>().AnyAsync(token));
        Assert.False(await db.Set<AccountDeletionJob>().AnyAsync(token));
        var snapshot = await DowngradeToDeletionAsync(db, lease, token);
        var history = await db.Database.GetAppliedMigrationsAsync(token);
        var error = await Assert.ThrowsAnyAsync<DbException>(() => db.GetService<IMigrator>().MigrateAsync(provider == PostgreSql ? LastPostgres : LastSql, token));
        Assert.True(error is PostgresException { SqlState: PostgreSqlRaised, MessageText: DowngradeRejected } ||
            error is SqlException { Number: SqlServerRaised, Message: DowngradeRejected });
        Assert.Equal(history, await db.Database.GetAppliedMigrationsAsync(token));
        Assert.True(snapshot == await BootstrapSnapshot.SnapshotAsync(lease, BootstrapSnapshotLayout.ControlledDeletion));
        Assert.False(await db.Set<ClosedAccountSubject>().AnyAsync(token));
        Assert.False(await db.Set<AccountDeletionJob>().AnyAsync(token));
    }

    /// <summary>Separately verifies the lawful ordinary-session downgrade with a version-two receipt and preserves the entire compatible bootstrap state.</summary>
    private static async Task<string> DowngradeToDeletionAsync(PlatformDbContext db, BootstrapDatabase lease, CancellationToken token)
    {
        var source = (await db.Database.GetAppliedMigrationsAsync(token)).ToArray();
        var deletion = source.Single(name => name.EndsWith(ControlledDeletion, StringComparison.Ordinal));
        Assert.Contains(source, name => name.EndsWith(OrdinarySession, StringComparison.Ordinal));
        var snapshot = await BootstrapSnapshot.SnapshotAsync(lease, BootstrapSnapshotLayout.ControlledDeletion);
        await db.GetService<IMigrator>().MigrateAsync(deletion, token);
        Assert.Equal(source.TakeWhile(name => name != deletion).Append(deletion), await db.Database.GetAppliedMigrationsAsync(token));
        var retained = await BootstrapSnapshot.SnapshotAsync(lease, BootstrapSnapshotLayout.ControlledDeletion);
        Assert.True(snapshot == retained);
        return retained;
    }

    /// <summary>Applies the production runtime grants to newly recreated tables after a historical schema round trip.</summary>
    internal static Task ProvisionAsync(BootstrapDatabase lease, PlatformDbContext db, CancellationToken token)
    {
        var connection = new DbConnectionStringBuilder { ConnectionString = lease.RuntimeConnection };
        return LocalRuntimeRoleProvisioner.ProvisionAsync(db, RuntimeStore.Platform, (string)connection[Password], token);
    }
}
