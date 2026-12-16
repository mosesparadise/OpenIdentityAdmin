using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises actual managed native caching through protected registration and real HTTPS on each supported provider.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedCacheHttpTests(BootstrapFixture fixture)
{
    /// <summary>Initial cache commits exactly one bound anonymous request and never grants administrator or managed human authentication.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_RealManagedRegistration_When_NativeCacheAndResumeRun_Then_OnlyBoundAnonymousRequestCommits(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        await ManagedRefreshEvidence.DiscoveryAsync(test);
        await ManagedRefreshEvidence.OfflineDeniedAsync(test);
        await RequireExplicitRegistrationAsync(test);
        var before = await test.SnapshotAsync();
        var initial = ManagedCacheTestContext.Initial();
        using var response = await test.SendAsync(initial);
        var resume = await test.ResumeAsync(response);
        var cached = await test.SnapshotAsync();
        var row = Assert.Single(cached.Interactions);
        var token = Assert.Single(cached.Tokens);
        Assert.Equal(test.Id, row.ApplicationId);
        Assert.Equal(token.Id, row.RequestId);
        Assert.Equal(ManagedLoginState.PendingPassword, row.State);
        Assert.Equal(300, row.ExpiresAt - row.CreatedAt);
        Assert.Equal(token.ExpirationDate, DateTimeOffset.FromUnixTimeSeconds(row.ExpiresAt).UtcDateTime);
        Assert.Null(row.UserId);
        Assert.Null(row.CeremonyId);
        Assert.Null(row.MfaVerifiedAt);
        Assert.Null(row.ConsentVerifiedAt);
        Assert.Null(token.Subject);
        Assert.Null(token.Authorization);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, token.Status);
        Assert.Equal(OpenIddictConstants.TokenTypeIdentifiers.Private.RequestToken, token.Type);
        Assert.Equal(0, cached.Authorizations);
        Assert.Equal(before.Sessions, cached.Sessions);
        using var pending = await test.SendAsync(resume);
        await ManagedHumanHttp.EntryAsync(pending);
        var after = await test.SnapshotAsync();
        Assert.Equal(row.ExpiresAt, Assert.Single(after.Interactions).ExpiresAt);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, Assert.Single(after.Tokens).Status);
        Assert.Equal(before.Sessions, after.Sessions);
        Assert.Equal(0, after.Authorizations);
    }

    /// <summary>Native consent metadata alone must never authorize a managed login or create a request token.</summary>
    private static async Task RequireExplicitRegistrationAsync(ManagedCacheTestContext test)
    {
        foreach (var unsupported in new[] { OpenIddictConstants.ConsentTypes.Implicit, OpenIddictConstants.ConsentTypes.External })
        {
            await ChangeConsentAsync(test, OpenIddictConstants.ConsentTypes.Explicit, unsupported);
            await RequireDenialAsync(test);
            await ChangeConsentAsync(test, unsupported, OpenIddictConstants.ConsentTypes.Explicit);
        }
        await Applications.ConsentPolicyEvidence.WithoutAsync(test.Http, test.Id, () => RequireDenialAsync(test));
    }

    /// <summary>Neither native drift nor a missing product decision can mint a request token or change persisted state.</summary>
    private static async Task RequireDenialAsync(ManagedCacheTestContext test)
    {
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        using var denied = await test.SendAsync(ManagedCacheTestContext.Initial());
        await ManagedCacheTestContext.UnavailableAsync(denied);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Simulates isolated registration drift on the disposable provider independently of the issuer's profile checks.</summary>
    private static async Task ChangeConsentAsync(ManagedCacheTestContext test, string expected, string next)
    {
        await using var scope = test.Http.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var registration = await database.Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(row => row.Id == test.Id, token);
        Assert.Equal(expected, registration.ConsentType);
        registration.ConsentType = next;
        Assert.Equal(1, await database.SaveChangesAsync(token));
    }
}
