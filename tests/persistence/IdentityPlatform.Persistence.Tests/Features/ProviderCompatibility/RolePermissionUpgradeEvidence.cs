using System.Data.Common;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercises the permission tables on each real provider and verifies a downgrade cannot discard live decisions or audit history.</summary>
internal static class RolePermissionUpgradeEvidence
{
    private const int LiveMinutes = 5;
    private const string Postgres = "PostgreSql", Actor = "synthetic-operator", Payload = "{}", Format = "N";
    private const string Event = "AdministratorGrantRemoved", User = "User", Role = "Role", Accepted = "Accepted", Permission = "audit.read";

    /// <summary>Checks that an idle schema can be rolled back while an active confirmation or a single durable audit detail prevents it.</summary>
    internal static async Task RequireAsync(string provider)
    {
        var prior = provider == Postgres ? DeviceKeyUpgradeTests.PgRecovery : DeviceKeyUpgradeTests.SqlRecovery;
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: prior);
        await fixture.MigrateAsync(null);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var now = DateTimeOffset.UtcNow;
        var intent = new RolePermissionIntent
        {
            Handle = Guid.NewGuid().ToString(Format),
            ActorId = Actor,
            Payload = Payload,
            CreatedAt = now.ToUnixTimeSeconds(),
            ExpiresAt = now.AddMinutes(LiveMinutes).ToUnixTimeSeconds()
        };
        db.Add(intent);
        await db.SaveChangesAsync(fixture.Token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(intent.Handle, await db.Set<RolePermissionIntent>().Select(row => row.Handle).SingleAsync(fixture.Token));
        db.Remove(intent);
        await db.SaveChangesAsync(fixture.Token);
        await fixture.MigrateAsync(prior);
        await fixture.MigrateAsync(null);
        await RequireAuditAsync(fixture, db, prior);
    }

    /// <summary>Retains the exact permission, its reviewed revision and its parent security event through a refused downgrade and repeated upgrade.</summary>
    private static async Task RequireAuditAsync(ManagedSchemaFixture fixture, PlatformDbContext db, string prior)
    {
        var audit = new SecurityAuditIntent { Event = Event, ActorType = User, TargetType = Role, Outcome = Accepted, OccurredAt = 1 };
        db.Add(audit);
        db.Add(new RolePermissionAuditDetail { AuditId = audit.Id, Permission = Permission, ReviewedAuthorityRevision = 1 });
        await db.SaveChangesAsync(fixture.Token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        await fixture.MigrateAsync(null);
        var detail = await db.Set<RolePermissionAuditDetail>().AsNoTracking().SingleAsync(fixture.Token);
        Assert.Equal(audit.Id, detail.AuditId);
        Assert.Equal(Permission, detail.Permission);
        Assert.Equal(1, detail.ReviewedAuthorityRevision);
        Assert.True(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.Id == audit.Id, fixture.Token));
    }
}
