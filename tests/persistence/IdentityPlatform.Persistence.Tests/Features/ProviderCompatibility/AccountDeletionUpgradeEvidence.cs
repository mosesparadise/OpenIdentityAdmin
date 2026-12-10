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
    private const string Legacy = "applications.read applications.write applications.credentials applications.disable scopes.read scopes.write " +
        "audiences.read audiences.write configuration.read configuration.evaluate users.read users.write users.disable users.unlock users.recovery " +
        "roles.read roles.write roles.permissions grants.read grants.revoke sessions.read sessions.revoke audit.read keys.read administrators.assign";

    /// <summary>A damaged platform bundle aborts upgrade. A complete one gains exactly deletion authority and retains every specialist choice.</summary>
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
        await fixture.MigrateAsync(null);
        await RequireGrantsAsync(db, platform, token);
        await fixture.MigrateAsync(prior);
        Assert.False(await db.RoleClaims.AnyAsync(row => row.ClaimValue == Delete, token));
        await fixture.MigrateAsync(null);
        await RequireReservationAsync(db, fixture, prior);
        await AccountDeletionRestoreEvidence.RequireAsync(db, token);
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
    private static async Task RequireGrantsAsync(PlatformDbContext db, IdentityRole platform, CancellationToken token)
    {
        var grants = await db.RoleClaims.AsNoTracking().Where(row => row.RoleId == platform.Id).Select(row => row.ClaimValue).ToArrayAsync(token);
        Assert.Equal(Legacy.Split(' ').Append(Delete).Order(StringComparer.Ordinal), grants.Order(StringComparer.Ordinal));
        Assert.Equal(ReadKeys, await db.RoleClaims.Where(row => row.RoleId != platform.Id).Select(row => row.ClaimValue).SingleAsync(token));
        Assert.NotEqual(platform.ConcurrencyStamp, await db.Roles.Where(role => role.Id == platform.Id).Select(role => role.ConcurrencyStamp).SingleAsync(token));
        Assert.Equal(1, await db.Set<AdministratorGovernance>().Select(row => row.AuthorityRevision).SingleAsync(token));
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
