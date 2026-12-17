using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises permanent consent through native request restoration and independent one-use code families on each store.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedRememberedTests(BootstrapFixture fixture)
{
    private const string Continue = "id=\"continue-link\"";
    private const string RememberButton = "Allow and remember";
    private const string Force = "consent";
    private const string Extra = "email openid";
    private const string Access = "access_token";
    private const string Revoked = "revoked";
    private const string Permanent = "permanent";

    /// <summary>Only an explicit opt-in skips subsequent approval. Both logins require fresh proof and retain separate token families.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_RememberedApproval_When_FreshProofRepeats_Then_RevokingParentCutsOffBothIndependentFamilies(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System));
        var first = await RememberAsync(test);
        await ManagedRefreshEvidence.OfflineDeniedAsync(test);
        var second = new ManagedTokenFlow(test);
        await second.CacheAsync();
        using var resumed = await second.CompleteFactorsAsync();
        Assert.Equal(HttpStatusCode.OK, resumed.StatusCode);
        Assert.True((await resumed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Contains(Continue, StringComparison.Ordinal));
        var secondAccess = await ExchangeAsync(test, second);
        var snapshot = await test.SnapshotAsync();
        Assert.Equal(3, snapshot.Authorizations);
        var parent = Assert.Single(snapshot.Interactions.Select(row => row.ConsentAuthorizationId).Distinct());
        Assert.NotNull(parent);
        Assert.Equal(2, snapshot.Interactions.Select(row => row.AuthorizationId).Distinct().Count());
        await RevokeAsync(test, parent);
        foreach (var access in new[] { first, secondAccess })
        {
            using var denied = await ManagedConsentTest.ReadAsync(test, access);
            await ManagedConsentTest.DeniedAsync(denied);
        }
        var next = new ManagedTokenFlow(test);
        await next.CacheAsync();
        await next.DecideAsync(approve: false);
        await new ManagedPreapprovalEvidence(test).FirstPartyAsync();
    }

    /// <summary>Requiring approval or asking for an additional assigned scope always returns to a real consent form.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ExactRememberedScopes_When_ConsentPromptOrLargerRequestArrives_Then_ExplicitReviewIsRequired(string provider)
    {
        var observer = new ConsentCommitObservation();
        var fault = new WithdrawalFault();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(observer, fault)));
        await ManagedConsentTest.SeedAsync(test);
        var access = await RememberAsync(test);
        var expanded = new ManagedTokenFlow(test, Extra);
        await expanded.CacheAsync();
        await expanded.DecideAsync(approve: false);
        var forced = new ManagedTokenFlow(test);
        await forced.CacheAsync(Force);
        await forced.DecideAsync(approve: false);
        Assert.Equal(2, (await test.SnapshotAsync()).Authorizations);
        await WithdrawalEvidence.VerifyAsync(test, provider, observer, fault, access);
        await new ManagedPreapprovalEvidence(test).ExternalAsync();
    }

    /// <summary>Submits the real protected opt-in decision without posting a user, scope, application or authorization identifier.</summary>
    private static async Task<string> RememberAsync(ManagedCacheTestContext test)
    {
        var flow = new ManagedTokenFlow(test);
        await flow.CacheAsync();
        var form = await flow.ConsentAsync(html => Assert.True(html.Contains(RememberButton, StringComparison.Ordinal)));
        using var decision = await ManagedHumanHttp.DecideAsync(test, form, remember: true);
        await ManagedTokenFlow.ResumeRedirectAsync(test, decision, flow.Resume);
        return await ExchangeAsync(test, flow);
    }

    /// <summary>Requires a real signed token pair with no leaked internal consent identifier and a working UserInfo response.</summary>
    internal static async Task<string> ExchangeAsync(ManagedCacheTestContext test, ManagedTokenFlow flow, string? assertion = null)
    {
        using var exchange = await flow.ExchangeAsync(await flow.CodeAsync(), assertion: assertion);
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        using var body = JsonDocument.Parse(await exchange.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.False(body.RootElement.TryGetProperty(OpenIddict.Abstractions.OpenIddictConstants.Parameters.RefreshToken, out _));
        var row = Assert.Single((await test.SnapshotAsync()).Interactions, value => value.RequestId == flow.RequestId);
        await ManagedTokenOracle.ValidateAsync(test, flow, body.RootElement, row.UserId!, multipleFlows: true);
        var access = body.RootElement.GetProperty(Access).GetString()!;
        using var info = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.RequireAsync(info, row.UserId!, email: null, verified: false);
        return access;
    }

    /// <summary>Independently invalidates only the permanent native authorization while leaving both code families valid.</summary>
    private static async Task RevokeAsync(ManagedCacheTestContext test, string parent)
    {
        await using var scope = test.Http.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var grant = await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().SingleAsync(value => value.Id == parent, token);
        Assert.Equal(Permanent, grant.Type);
        grant.Status = Revoked;
        await database.SaveChangesAsync(token);
    }
}
