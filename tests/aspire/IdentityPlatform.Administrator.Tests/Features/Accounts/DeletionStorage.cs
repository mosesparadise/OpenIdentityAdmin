using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Seeds and observes actual provider records independently of the closure status projection.</summary>
internal static class DeletionStorage
{
    private const string Private = "synthetic-deletion-payload", Provider = "fixture-provider", Attribute = "fixture-attribute";
    private const string ConsentScopes = """["openid","email"]""", Properties = """{"fixture":"private"}""";
    internal const int Backlog = 129;

    /// <summary>Establishes a real password so the issuer can prove owner authentication and email confirmation independently.</summary>
    internal static async Task AddPasswordAsync(ApplicationHttpFixture test, string id, string password)
    {
        await using var scope = test.Environment.Issuer.Account.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var user = await manager.FindByIdAsync(id);
        Assert.NotNull(user);
        Assert.True((await manager.AddPasswordAsync(user, password)).Succeeded);
    }

    /// <summary>Adds personal Identity, session, consent and token data and an independent same-address recovery generation.</summary>
    internal static async Task SeedAsync(ApplicationHttpFixture test, string id, DisablementEvidence native)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        Assert.True(user.EmailConfirmed);
        var now = test.Now.ToUnixTimeSeconds();
        db.Add(new LocalIdentitySession
        {
            Id = Guid.NewGuid().ToString(),
            UserId = id,
            SecurityStamp = user.SecurityStamp!,
            AuthenticatedAt = now,
            ExpiresAt = test.SignedAccessExpiry.ToUnixTimeSeconds()
        });
        db.Add(new IdentityUserClaim<string> { UserId = id, ClaimType = Attribute, ClaimValue = Private });
        db.Add(new IdentityUserLogin<string> { UserId = id, LoginProvider = Provider, ProviderKey = Private });
        db.Add(new IdentityUserToken<string> { UserId = id, LoginProvider = Provider, Name = Attribute, Value = Private });
        var custom = new IdentityRole { Name = Attribute, NormalizedName = Attribute.ToUpperInvariant() };
        db.Roles.Add(custom);
        db.Add(new IdentityUserRole<string> { UserId = id, RoleId = custom.Id });
        db.UserPasskeys.Add(new IdentityUserPasskey<string>
        {
            UserId = id,
            CredentialId = Guid.NewGuid().ToByteArray(),
            Data = new IdentityPasskeyData
            {
                PublicKey = Guid.NewGuid().ToByteArray(),
                Name = Private,
                CreatedAt = test.Now,
                AttestationObject = [],
                ClientDataJson = []
            }
        });
        await SeedProtocolAsync(db, id, native, token);
    }

    /// <summary>Seeds permanent consent, an unowned child token, a terminal payload and multiple complete native batches.</summary>
    private static async Task SeedProtocolAsync(PlatformDbContext db, string id, DisablementEvidence native, CancellationToken token)
    {
        var consent = new OpenIddictEntityFrameworkCoreAuthorization
        {
            Id = Guid.NewGuid().ToString(),
            Subject = id,
            Type = AuthorizationTypes.Permanent,
            Status = Statuses.Valid,
            Scopes = ConsentScopes,
            Properties = Properties
        };
        db.Add(consent);
        var history = await db.Set<OpenIddictEntityFrameworkCoreToken>().SingleAsync(row => row.Id == native.History, token);
        history.Payload = Private;
        db.Add(new OpenIddictEntityFrameworkCoreToken
        {
            Id = Guid.NewGuid().ToString(),
            Authorization = consent,
            Subject = null,
            Type = TokenTypeIdentifiers.Private.RequestToken,
            Status = Statuses.Inactive,
            Payload = Private
        });
        for (var index = 0; index < Backlog; index++)
        {
            db.Add(new OpenIddictEntityFrameworkCoreToken
            {
                Id = Guid.NewGuid().ToString(),
                Subject = id,
                Authorization = consent,
                Type = TokenTypeIdentifiers.RefreshToken,
                Status = Statuses.Valid,
                Payload = Private
            });
        }
        await db.SaveChangesAsync(token);
    }

    /// <summary>Confirms profile purge, durable subject reservation, exact retained native history and independent recovery state.</summary>
    internal static async Task RequireCompletedAsync(ApplicationHttpFixture test, string id, string peer, DisablementEvidence native)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.True(await db.Set<ClosedAccountSubject>().AnyAsync(row => row.SubjectId == id, token));
        Assert.False(await db.Users.AnyAsync(row => row.Id == id, token));
        Assert.False(await db.UserRoles.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserTokens.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserLogins.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserClaims.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.UserPasskeys.AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, token));
        var untouched = await db.Set<RecoveryRequest>().SingleAsync(row => row.UserId == peer, token);
        var peerAccount = await db.Users.SingleAsync(row => row.Id == peer, token);
        Assert.True(untouched.ConfirmAddress && !untouched.Consumed && untouched.Binding == RecoveryRequest.Bind(peerAccount, confirmAddress: true));
        Assert.False(await db.Set<LocalIdentitySession>().AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.Set<LocalIdentitySession>().Where(row => row.Id == native.OtherSession).Select(row => row.Revoked).SingleAsync(token));
        await RequireGrantsAsync(db, id, native, token);
        await RequireReservedAsync(test, id);
    }

    /// <summary>Verifies the replacement has its own unconfirmed profile and no retained sessions, tokens, consent or recovery work.</summary>
    internal static async Task RequireReplacementAsync(ApplicationHttpFixture test, string id)
    {
        Assert.False((await AccountEditorEvidence.ReadAsync(test, id)).EmailConfirmed);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.False(await db.Set<LocalIdentitySession>().AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, token));
        Assert.False(await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Subject == id, token));
        Assert.False(await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(row => row.Subject == id, token));
    }

    /// <summary>Calls the ordinary native manager directly to prove the former subject can never be allocated to another profile.</summary>
    private static async Task RequireReservedAsync(ApplicationHttpFixture test, string id)
    {
        const string FreshName = "different-deletion-subject";
        await using var scope = test.Environment.Issuer.Account.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        Assert.False((await manager.CreateAsync(new PlatformUser { Id = id, UserName = FreshName })).Succeeded);
        Assert.Null(await manager.FindByIdAsync(id));
    }

    /// <summary>Counts the exact linked and standalone records, including a collation neighbour that must remain untouched.</summary>
    private static async Task RequireGrantsAsync(PlatformDbContext db, string id, DisablementEvidence native, CancellationToken token)
    {
        var consent = await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().SingleAsync(row => row.Subject == id && row.Application == null, token);
        Assert.Equal(Statuses.Revoked, consent.Status);
        Assert.True(consent.Properties is null && consent.Scopes is null);
        var tokens = db.Set<OpenIddictEntityFrameworkCoreToken>();
        var linked = await tokens.Where(row => row.Authorization!.Id == consent.Id).ToListAsync(token);
        Assert.Equal(Backlog + 1, linked.Count);
        Assert.All(linked, row => Assert.True(row.Status == Statuses.Revoked && row.Payload is null && row.Properties is null && row.ReferenceId is null));
        var history = await tokens.SingleAsync(row => row.Id == native.History, token);
        Assert.True(history.Status == Statuses.Redeemed && history.Payload is null);
        Assert.Equal(Statuses.Revoked, await tokens.Where(row => row.Id == native.Standalone).Select(row => row.Status).SingleAsync(token));
        Assert.Equal(Statuses.Valid, await tokens.Where(row => row.Id == native.Alias).Select(row => row.Status).SingleAsync(token));
    }
}
