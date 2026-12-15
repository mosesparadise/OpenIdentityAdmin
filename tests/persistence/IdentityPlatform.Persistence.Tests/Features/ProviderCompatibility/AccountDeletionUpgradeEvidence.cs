using System.Data.Common;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Verifies platform-only authority upgrades, preservation of historical bootstrap receipts, and durable subject reservations on both providers.</summary>
internal static class AccountDeletionUpgradeEvidence
{
    private const string PostgreSql = "PostgreSql", Platform = "PlatformAdministrator", Auditor = "Auditor", ClaimType = "identityplatform.permission";
    private const string Delete = "users.delete", ReadKeys = "keys.read", Subject = "old-subject", Actor = "operator-subject";
    private const string Preapprove = "applications.preapprove", Unrelated = "unrelated";
    private const int ClaimLimit = 128, UpgradedRevision = 2, DuplicateGrantCount = 2;
    private const string Legacy = "applications.read applications.write applications.credentials applications.disable scopes.read scopes.write " +
        "audiences.read audiences.write configuration.read configuration.evaluate users.read users.write users.disable users.unlock users.recovery " +
        "roles.read roles.write roles.permissions grants.read grants.revoke sessions.read sessions.revoke audit.read keys.read administrators.assign";

    /// <summary>A damaged platform bundle aborts upgrade. Only the platform gains deletion and preapproval authority, preserving every specialist choice.</summary>
    internal static async Task RequireAsync(string provider)
    {
        var prior = provider == PostgreSql ? DeviceKeyUpgradeTests.PgPermissions : DeviceKeyUpgradeTests.SqlPermissions;
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: prior);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var platform = await SeedAsync(db, token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(null));
        Assert.Equal(0, await db.Set<AdministratorGovernance>().Select(row => row.AuthorityRevision).SingleAsync(token));
        db.RoleClaims.Add(Claim(platform.Id, ReadKeys));
        await db.SaveChangesAsync(token);
        var predecessor = provider == PostgreSql ? DeviceKeyUpgradeTests.PgConsent : DeviceKeyUpgradeTests.SqlConsent;
        await fixture.MigrateAsync(predecessor);
        var stamp = await db.Roles.Where(role => role.Id == platform.Id).Select(role => role.ConcurrencyStamp).SingleAsync(token);
        Assert.NotEqual(platform.ConcurrencyStamp, stamp);
        await RequirePreapprovalGuardsAsync(db, fixture, platform.Id);
        Assert.Equal(stamp, await db.Roles.Where(role => role.Id == platform.Id).Select(role => role.ConcurrencyStamp).SingleAsync(token));
        await fixture.MigrateAsync(null);
        await RequireGrantsAsync(db, platform, stamp, token);
        await fixture.MigrateAsync(provider == PostgreSql ? DeviceKeyUpgradeTests.PgPreapproval : DeviceKeyUpgradeTests.SqlPreapproval);
        await RequireUnambiguousDowngradeAsync(db, fixture, platform.Id, predecessor);
        await fixture.MigrateAsync(prior);
        Assert.False(await db.RoleClaims.AnyAsync(row => row.ClaimValue == Delete || row.ClaimValue == Preapprove, token));
        await fixture.MigrateAsync(null);
        await RequireReservationAsync(db, fixture, prior);
        await AccountDeletionRestoreEvidence.RequireAsync(db, token);
    }

    /// <summary>Both providers preserve duplicate authority evidence and migration history rather than silently repairing it during rollback.</summary>
    private static async Task RequireUnambiguousDowngradeAsync(PlatformDbContext db, ManagedSchemaFixture fixture, string role, string target)
    {
        var duplicate = Claim(role, Preapprove);
        db.Add(duplicate);
        await db.SaveChangesAsync(fixture.Token);
        var history = await db.Database.GetAppliedMigrationsAsync(fixture.Token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(target));
        Assert.Equal(history, await db.Database.GetAppliedMigrationsAsync(fixture.Token));
        Assert.Equal(DuplicateGrantCount, await db.RoleClaims.CountAsync(row => row.RoleId == role && row.ClaimValue == Preapprove, fixture.Token));
        db.Remove(duplicate);
        await db.SaveChangesAsync(fixture.Token);
    }

    /// <summary>Refuses a preexisting specialist exception, an over-capacity role and a missing predecessor grant without partial activation.</summary>
    private static async Task RequirePreapprovalGuardsAsync(PlatformDbContext db, ManagedSchemaFixture fixture, string role)
    {
        var token = fixture.Token;
        var other = await db.Roles.Where(value => value.Name == Auditor).Select(value => value.Id).SingleAsync(token);
        var unexpected = Claim(other, Preapprove);
        db.Add(unexpected);
        await db.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(null));
        Assert.Equal(other, await db.RoleClaims.Where(row => row.ClaimValue == Preapprove).Select(row => row.RoleId).SingleAsync(token));
        db.Remove(unexpected);
        var count = await db.RoleClaims.CountAsync(row => row.RoleId == role, token);
        var extra = Enumerable.Range(count, ClaimLimit - count).Select(_ =>
            new IdentityRoleClaim<string> { RoleId = role, ClaimType = Unrelated, ClaimValue = Unrelated }).ToArray();
        db.RoleClaims.AddRange(extra);
        await db.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(null));
        db.RoleClaims.RemoveRange(extra);
        var deletion = await db.RoleClaims.SingleAsync(row => row.RoleId == role && row.ClaimValue == Delete, token);
        db.Remove(deletion);
        await db.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(null));
        Assert.Equal(1, await db.Set<AdministratorGovernance>().Select(row => row.AuthorityRevision).SingleAsync(token));
        Assert.False(await db.RoleClaims.AnyAsync(row => row.ClaimValue == Preapprove, token));
        db.RoleClaims.Add(Claim(role, Delete));
        await db.SaveChangesAsync(token);
    }

    /// <summary>Creates a v1 receipt and two recognized roles with an intentionally missing platform permission and a reduced specialist bundle.</summary>
    private static async Task<IdentityRole> SeedAsync(PlatformDbContext db, CancellationToken token)
    {
        var platform = new IdentityRole(Platform) { NormalizedName = Platform.ToUpperInvariant() };
        var auditor = new IdentityRole(Auditor) { NormalizedName = Auditor.ToUpperInvariant() };
        db.AddRange(platform, auditor);
        db.RoleClaims.AddRange(Legacy.Split(' ').Where(value => value != ReadKeys).Select(value => Claim(platform.Id, value)));
        db.RoleClaims.Add(Claim(auditor.Id, ReadKeys));
        db.Add(new AdministratorBootstrapReceipt
        {
            OperationId = Guid.NewGuid(),
            OriginalNormalizedUserName = Actor.ToUpperInvariant(),
            UserId = Actor,
            BundleVersion = 1
        });
        (await db.Set<AdministratorGovernance>().SingleAsync(token)).BootstrapConsumed = true;
        await db.SaveChangesAsync(token);
        return platform;
    }

    /// <summary>Builds a payload for a single previously stored native grant.</summary>
    private static IdentityRoleClaim<string> Claim(string role, string permission) =>
        new()
        {
            RoleId = role,
            ClaimType = ClaimType,
            ClaimValue = permission
        };

    /// <summary>Compares independent stored permission values and observes the new role version without rewriting the old receipt.</summary>
    private static async Task RequireGrantsAsync(PlatformDbContext db, IdentityRole platform, string? priorStamp, CancellationToken token)
    {
        var grants = await db.RoleClaims.AsNoTracking().Where(row => row.RoleId == platform.Id).Select(row => row.ClaimValue).ToArrayAsync(token);
        Assert.Equal(Legacy.Split(' ').Append(Delete).Append(Preapprove).Order(StringComparer.Ordinal), grants.Order(StringComparer.Ordinal));
        Assert.Equal(ReadKeys, await db.RoleClaims.Where(row => row.RoleId != platform.Id).Select(row => row.ClaimValue).SingleAsync(token));
        Assert.NotEqual(priorStamp, await db.Roles.Where(role => role.Id == platform.Id).Select(role => role.ConcurrencyStamp).SingleAsync(token));
        Assert.Equal(UpgradedRevision, await db.Set<AdministratorGovernance>().Select(row => row.AuthorityRevision).SingleAsync(token));
        Assert.Equal(1, await db.Set<AdministratorBootstrapReceipt>().Select(row => row.BundleVersion).SingleAsync(token));
    }

    /// <summary>The receipt can expire independently, and even an otherwise empty permanent subject reservation prevents downgrade.</summary>
    private static async Task RequireReservationAsync(PlatformDbContext db, ManagedSchemaFixture fixture, string prior)
    {
        var subject = new ClosedAccountSubject { SubjectId = Subject };
        var job = new AccountDeletionJob { SubjectId = Subject, Id = Guid.NewGuid(), OriginalActorId = Actor, ActorId = Actor };
        db.AddRange(subject, job);
        await db.SaveChangesAsync(fixture.Token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.True(await db.Set<AccountDeletionJob>().AnyAsync(row => row.Id == job.Id, fixture.Token));
        db.Remove(job);
        await db.SaveChangesAsync(fixture.Token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(Subject, await db.Set<ClosedAccountSubject>().Select(row => row.SubjectId).SingleAsync(fixture.Token));
    }
}
