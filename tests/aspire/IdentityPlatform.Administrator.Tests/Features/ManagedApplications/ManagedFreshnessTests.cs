using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using Microsoft.AspNetCore.WebUtilities;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises actual managed native denial, cached restoration and signed authentication time without exposing callback values.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedFreshnessTests(BootstrapFixture fixture)
{
    private const string Silent = "none";
    private const string Both = "login consent";
    private const string Consent = "consent";
    private const string Zero = "0";
    private const string One = "1";
    private const string OpenId = "openid";
    private const int Elapsed = 2;
    private const string Error = "error";
    private const string Description = "error_description";
    private const string State = "state";
    private const string Issuer = "iss";
    private const string LoginRequired = "login_required";
    private const string Cookie = "Set-Cookie";

    /// <summary>A registered silent request never creates a cookie, interaction, grant, credential or redirect to a changed callback.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_NoManagedSession_When_ClientRequestsSilence_Then_OnlyValidatedLoginDenialIsReturned(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        var initial = ManagedCacheTestContext.Initial();
        initial[OpenIddictConstants.Parameters.Prompt] = Silent;
        using var response = await test.SendAsync(initial);
        await RequireLoginAsync(test, response, initial[State]);
        await new ManagedPreapprovalEvidence(test).DesignateAsync();
        using var approved = await test.SendAsync(initial);
        await RequireLoginAsync(test, approved, initial[State]);
        initial[OpenIddictConstants.Parameters.RedirectUri] += Consent;
        using var invalid = await test.SendAsync(initial);
        Assert.Null(invalid.Headers.Location);
        var snapshot = await test.SnapshotAsync();
        Assert.Empty(snapshot.Interactions);
        Assert.Empty(snapshot.Tokens);
        Assert.Equal(0, snapshot.Authorizations);
    }

    /// <summary>Fresh proof completes once, even when login and consent are both requested. The timestamp predates code and token creation.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ZeroAgeAndBothPrompts_When_OneCeremonyCompletes_Then_OnlyIdentityTokenReportsOriginalProof(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        var flow = new ManagedTokenFlow(test);
        await flow.CacheAsync(Both, Zero);
        using var changed = await test.SendAsync(new(flow.Resume)
        {
            [OpenIddictConstants.Parameters.MaxAge] = One
        });
        Assert.Null(changed.Headers.Location);
        await flow.DecideAsync();
        var row = Assert.Single((await test.SnapshotAsync()).Interactions);
        Assert.NotNull(row.PasswordVerifiedAt);
        test.Http.Environment.Issuer.Account.Journey.Clock.Now = test.Http.Now.AddSeconds(Elapsed);
        using var response = await flow.ExchangeAsync(await flow.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        await ManagedTokenOracle.ValidateAsync(test, flow, payload.RootElement, row.UserId!, projection: new(OpenId, AuthenticatedAt: row.PasswordVerifiedAt));
    }

    /// <summary>Time spent reviewing consent counts against a positive age limit. A stale proof cannot issue a code.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ExpiredPositiveAge_When_ApprovedRequestResumes_Then_LoginIsRequiredWithoutGrant(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        var flow = new ManagedTokenFlow(test);
        await flow.CacheAsync(Consent, One);
        var form = await flow.ConsentAsync();
        test.Http.Environment.Issuer.Account.Journey.Clock.Now = test.Http.Now.AddSeconds(Elapsed);
        using var stale = await ManagedHumanHttp.DecideAsync(test, form, remember: true);
        await ManagedTokenFlow.ResumeRedirectAsync(test, stale, flow.Resume);
        using var response = await test.SendAsync(flow.Resume);
        await RequireLoginAsync(test, response, flow.OriginalState);
        var snapshot = await test.SnapshotAsync();
        Assert.Null(Assert.Single(snapshot.Interactions).CodeId);
        Assert.Equal(0, snapshot.Authorizations);
    }

    /// <summary>Requires an exact scalar native query response without credentials, cookies or echoed request parameters.</summary>
    private static async Task RequireLoginAsync(ManagedCacheTestContext test, HttpResponseMessage response, string original)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(response.Headers.Location?.GetLeftPart(UriPartial.Path) == test.CallbackUri && string.IsNullOrEmpty(response.Headers.Location.Fragment));
        var fields = QueryHelpers.ParseQuery(response.Headers.Location!.Query);
        Assert.True(fields.Keys.ToHashSet(StringComparer.Ordinal).SetEquals([Error, Description, State, Issuer]) && fields.All(pair => pair.Value.Count == 1));
        Assert.True(fields[Error][0] == LoginRequired && fields[State][0] == original && fields[Issuer][0] == test.Http.Environment.Profile.Issuer.AbsoluteUri);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        Assert.False(response.Headers.Contains(Cookie));
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }
}
