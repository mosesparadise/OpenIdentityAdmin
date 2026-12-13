using System.Data.Common;
using System.Globalization;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercises the additive upgrade and inclusive ended-session retention on both native database engines.</summary>
internal static class OrdinarySessionUpgradeEvidence
{
    private const string PostgreSql = "PostgreSql", Legacy = "prior-issuer-session", Subject = "session-owner", Stamp = "original-stamp";
    private const string Prefix = "o1.", UpperPrefix = "O1.";
    private const int Days = 2, Batch = 64, HandleWidth = 40;
    private const int EligibleSessions = 3;
    private const long End = 1000000, Future = End + 864000;
    private const string HandleFormat = "D40";
    private const string InsertPrior = """
        INSERT INTO "platform"."LocalIdentitySession" ("Id", "UserId", "SecurityStamp", "AuthenticatedAt", "ExpiresAt", "Revoked")
        VALUES ({0}, {1}, {2}, {3}, {4}, {5})
        """;

    /// <summary>Writes with the actual prior layout, migrates, and checks retained records and the initialized global budget.</summary>
    internal static async Task RequireAsync(string provider)
    {
        var prior = provider == PostgreSql ? DeviceKeyUpgradeTests.PgDeletion : DeviceKeyUpgradeTests.SqlDeletion;
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: prior);
        await using var scope = fixture.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        await database.Database.ExecuteSqlRawAsync(InsertPrior, [Legacy, Subject, Stamp, 0L, End, false], token);
        await fixture.MigrateAsync(null);
        var legacy = await database.Set<LocalIdentitySession>().AsNoTracking().SingleAsync(token);
        Assert.Equal((Legacy, Subject, Stamp, 0L, End, false, (long?)null),
            (legacy.Id, legacy.UserId, legacy.SecurityStamp, legacy.AuthenticatedAt, legacy.ExpiresAt, legacy.Revoked, legacy.EndedAt));
        var window = await database.Set<OrdinarySignInWindow>().AsNoTracking().SingleAsync(token);
        Assert.Equal((1, 0L, 0), (window.Id, window.StartedAt, window.Attempts));
        await RequirePasskeyGuardAsync(fixture, database, provider);
        await RequireRegistrationAsync(fixture, database, provider);
        await RequireRetentionAsync(database, token);
        await RequireDowngradeAsync(fixture, database, prior);
    }

    /// <summary>Refuses rollback while the administrator key or its session history would be lost.</summary>
    private static async Task RequirePasskeyGuardAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider)
    {
        var prior = provider == PostgreSql ? DeviceKeyUpgradeTests.PgSelfService : DeviceKeyUpgradeTests.SqlSelfService;
        var token = fixture.Token;
        var user = new PlatformUser { Id = Subject };
        var enrollment = new AdministratorEnrollment { UserId = Subject };
        var authentication = new AdministratorAuthentication { UserId = Subject };
        var key = new AdministratorPasskey { UserId = Subject, Binding = Stamp };
        database.AddRange(user, enrollment, authentication, key);
        await database.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(Stamp, await database.Set<AdministratorPasskey>().Select(row => row.Binding).SingleAsync(token));
        database.Remove(key);
        const string Method = "passkey";
        var session = new AdministratorSession
        {
            UserId = Subject,
            SecurityStamp = Stamp,
            PublicId = Stamp,
            AuthenticationMethods = Method,
            ExpiresAt = End,
            Revoked = true
        };
        database.Add(session);
        await database.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(Method, await database.Set<AdministratorSession>().Select(row => row.AuthenticationMethods).SingleAsync(token));
        database.RemoveRange(session, authentication, enrollment, user);
        await database.SaveChangesAsync(token);
    }

    /// <summary>Requires a clean pending queue and prevents downgrade from silently removing pending mail.</summary>
    private static async Task RequireRegistrationAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string provider)
    {
        var prior = provider == PostgreSql ? OrdinarySessionSchemaWitness.PgMigration : OrdinarySessionSchemaWitness.SqlMigration;
        var token = fixture.Token;
        var requests = database.Set<RegistrationRequest>();
        Assert.False(await requests.AnyAsync(token));
        const int WindowCount = 4;
        Assert.Equal(WindowCount, await database.Set<PublicRequestWindow>().CountAsync(row => row.Attempts == 0 && row.StartedAt == 0, token));
        var cooldown = new ResetCooldown { Subject = Subject, Recipient = Stamp, ExpiresAt = Future };
        database.Add(cooldown);
        await database.SaveChangesAsync(token);
        var registration = provider == PostgreSql ? DeviceKeyUpgradeTests.PgRegistration : DeviceKeyUpgradeTests.SqlRegistration;
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(registration));
        Assert.Equal(Subject, await database.Set<ResetCooldown>().Select(row => row.Subject).SingleAsync(token));
        database.Remove(cooldown);
        await database.SaveChangesAsync(token);
        var pending = new RegistrationRequest { Id = Guid.NewGuid(), Recipient = Subject, Envelope = [1] };
        database.Add(pending);
        await database.SaveChangesAsync(token);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(pending.Id, await requests.Select(row => row.Id).SingleAsync(token));
        database.Remove(pending);
        await database.SaveChangesAsync(token);
    }

    /// <summary>Checks expiry, earlier revocation, exact cutoff, active protection and case-sensitive separation from other issuer sessions.</summary>
    private static async Task RequireRetentionAsync(PlatformDbContext database, CancellationToken token)
    {
        var expired = Session('a', End);
        var revoked = Session('b', Future, true, End);
        var earlierExpiry = Session('c', End, true, Future);
        var active = Session('d', Future, false, End);
        var other = Session('e', End, prefix: UpperPrefix);
        database.AddRange(expired, revoked, earlierExpiry, active, other);
        await database.SaveChangesAsync(token);
        var policy = new OrdinarySessionPolicy { RetentionDays = Days };
        var boundary = DateTimeOffset.FromUnixTimeSeconds(End).AddDays(Days);
        Assert.Equal(0, await OrdinarySessionRetention.PruneAsync(database, policy, boundary.AddSeconds(-1), token));
        Assert.Equal(EligibleSessions, await OrdinarySessionRetention.PruneAsync(database, policy, boundary, token));
        var retained = await database.Set<LocalIdentitySession>().AsNoTracking().Select(row => row.Id).ToArrayAsync(token);
        Assert.Equal(new[] { Legacy, active.Id, other.Id }.Order(StringComparer.Ordinal), retained.Order(StringComparer.Ordinal));
        await RequireBoundAsync(database, policy, boundary, token);
    }

    /// <summary>Makes a second batch necessary and requires each native provider to delete no more than the configured batch size.</summary>
    private static async Task RequireBoundAsync(PlatformDbContext database, OrdinarySessionPolicy policy, DateTimeOffset boundary, CancellationToken token)
    {
        for (var index = 0; index <= Batch; index++)
        {
            database.Add(new LocalIdentitySession
            {
                Id = Prefix + index.ToString(HandleFormat, CultureInfo.InvariantCulture),
                UserId = Subject,
                SecurityStamp = Stamp,
                ExpiresAt = End
            });
        }
        await database.SaveChangesAsync(token);
        Assert.Equal(Batch, await OrdinarySessionRetention.PruneAsync(database, policy, boundary, token));
        Assert.Equal(1, await OrdinarySessionRetention.PruneAsync(database, policy, boundary, token));
        Assert.Equal(0, await OrdinarySessionRetention.PruneAsync(database, policy, boundary, token));
    }

    /// <summary>Requires a populated downgrade to roll back, then preserves legacy and differently cased sessions through an empty-ordinary round trip.</summary>
    private static async Task RequireDowngradeAsync(ManagedSchemaFixture fixture, PlatformDbContext database, string prior)
    {
        var sessions = database.Set<LocalIdentitySession>();
        var active = Prefix + new string('d', HandleWidth);
        var owned = sessions.Where(row => row.Id == active);
        Assert.Equal(1, await owned.ExecuteUpdateAsync(update => update.SetProperty(row => row.EndedAt, (long?)null), fixture.Token));
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        Assert.Equal(Future, await owned.Select(row => row.ExpiresAt).SingleAsync(fixture.Token));
        Assert.Equal(1, await owned.ExecuteDeleteAsync(fixture.Token));
        await fixture.MigrateAsync(prior);
        await fixture.MigrateAsync(null);
        var retained = await sessions.AsNoTracking().Select(row => row.Id).ToArrayAsync(fixture.Token);
        var other = UpperPrefix + new string('e', HandleWidth);
        Assert.Equal(new[] { Legacy, other }.Order(StringComparer.Ordinal), retained.Order(StringComparer.Ordinal));
    }

    /// <summary>Creates a deterministic session without deriving its scheme or state from the implementation under test.</summary>
    private static LocalIdentitySession Session(char fill, long expiry, bool revoked = false, long? ended = null, string prefix = Prefix) =>
        new()
        {
            Id = prefix + new string(fill, HandleWidth),
            UserId = Subject,
            SecurityStamp = Stamp,
            ExpiresAt = expiry,
            Revoked = revoked,
            EndedAt = ended
        };
}
