using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Reads independently committed state, including standalone, historical and collation-alias tokens.</summary>
internal sealed record DisablementEvidence(string Standalone, string History, string Alias, string OtherSession)
{
    private const string Padding = " ";
    private const string Audit = "UserDisabledForSecurity", User = "User";

    /// <summary>Seeds independent controls in the same native database as the genuine signed session.</summary>
    internal static async Task<DisablementEvidence> SeedAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var actor = await database.Users.AsNoTracking().SingleAsync(row => row.Id == test.Environment.Issuer.Account.ActorId, token);
        var session = new LocalIdentitySession
        {
            Id = Guid.NewGuid().ToString(),
            UserId = actor.Id,
            SecurityStamp = actor.SecurityStamp!,
            AuthenticatedAt = test.Now.ToUnixTimeSeconds(),
            ExpiresAt = test.SignedAccessExpiry.ToUnixTimeSeconds()
        };
        var standalone = Entry(id, Statuses.Inactive);
        var history = Entry(id, Statuses.Redeemed);
        var alias = Entry(id + Padding, Statuses.Valid);
        database.AddRange(standalone, history, alias, session);
        await database.SaveChangesAsync(token);
        return new(standalone.Id!, history.Id!, alias.Id!, session.Id);
    }

    /// <summary>Creates a token with no authorization, independently of the real code's native grant.</summary>
    private static OpenIddictEntityFrameworkCoreToken Entry(string subject, string status) =>
        new()
        {
            Id = Guid.NewGuid().ToString(),
            Subject = subject,
            Type = TokenTypeIdentifiers.RefreshToken,
            Status = status
        };

    /// <summary>Requires native state and reason-coded audit to agree after both rollback and success.</summary>
    internal async Task RequireAsync(ApplicationHttpFixture test, string id, string session, bool revoked)
    {
        await RequireAccessAsync(test, id, session, revoked);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var audits = await db.Set<SecurityAuditIntent>().Where(row => row.Event == Audit).ToArrayAsync(token);
        if (revoked)
        {
            var audit = Assert.Single(audits);
            Assert.Equal((test.Environment.Issuer.Account.ActorId, User, id), (audit.ActorId, audit.TargetType, audit.TargetId));
        }
        else
        {
            Assert.Empty(audits);
        }
    }

    /// <summary>Checks the exact subject's native sessions, grants and revocable tokens against unrelated and historical controls.</summary>
    internal async Task RequireAccessAsync(ApplicationHttpFixture test, string id, string session, bool revoked)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var digest = FactorBinding.Digest(id);
        Assert.Equal(revoked, await db.Set<ConsentSuspension>().AsNoTracking().AnyAsync(row => row.Subject == digest && row.Through > 0, token));
        var statuses = await db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Id == Standalone || row.Id == History || row.Id == Alias)
            .ToDictionaryAsync(row => row.Id!, row => row.Status, token);
        Assert.Equal(revoked ? Statuses.Revoked : Statuses.Inactive, statuses[Standalone]);
        Assert.Equal(Statuses.Redeemed, statuses[History]);
        Assert.Equal(Statuses.Valid, statuses[Alias]);
        Assert.Equal(revoked, await db.Set<LocalIdentitySession>().Where(row => row.Id == session).Select(row => row.Revoked).SingleAsync(token));
        Assert.False(await db.Set<LocalIdentitySession>().Where(row => row.Id == OtherSession).Select(row => row.Revoked).SingleAsync(token));
        var grants = await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().Where(row => row.Subject == id).Select(row => row.Status).ToArrayAsync(token);
        Assert.NotEmpty(grants);
        Assert.All(grants, status => Assert.Equal(revoked ? Statuses.Revoked : Statuses.Valid, status));
    }
}
