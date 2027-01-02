using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Exercise one-time codes and rotating offline families under observable authenticated contention.</summary>
[Collection("administrator-bootstrap")]
public sealed class CapacityReplayTests(BootstrapFixture fixture, ITestOutputHelper output)
{
    private const string Marker = "CAPACITY_REPLAY ", Retained = "CAPACITY_REPLAY_RETAINED ", Callback = "/callback";

    /// <summary>Observe a real catalogue read waiting with both issuer requests during each single-use race.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_TwoIssuersUnderTraffic_When_CodeAndRefreshAreReplayed_Then_OnlyTheAffectedCredentialsAreLost(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        var history = CapacityHistory.Selected();
        await using var prepared = fixture.WithPreparation(history.PrepareAsync);
        var cookies = new CookieContainer();
        await using var http = await ApplicationHttpFixture.CreateAsync(prepared, provider, managed: true, distinctSites: true,
            sharedCookies: cookies, clock: new FactorClock(TimeProvider.System), configureIssuer: CapacityRace.Primary, configureApi: CapacityRace.Api);
        var environment = http.Environment;
        var journey = environment.Issuer.Account.Journey;
        var profile = environment.Profile;
        await using var api = await ApplicationApiHost.CreateAsync(journey, provider, profile.Issuer, new Uri(profile.ClientUri, Callback).AbsoluteUri,
            configure: CapacityRace.Api);
        using var endpoint = new BrowserHttpsEndpoint(ipAddress: true);
        await using var client = await environment.StartPeerAsync(endpoint, api.Address);
        using var second = ApplicationHttpFixture.Client(endpoint.Address, cookies);
        second.DefaultRequestHeaders.Host = profile.ClientUri.Authority;
        var catalogue = await CapacityCatalogue.LoadAsync(journey.Lease.Runtime, http.Browser, second, token);
        using var issuer = new BrowserHttpsEndpoint();
        await using var host = await BrowserIssuerHost.CreateHttpsAsync(journey, provider, profile.Registration, profile.ClientUri,
            issuer, configure: CapacityRace.Peer, managed: true);
        using var peer = CapacityMachine.Transport(issuer.Address);
        peer.DefaultRequestHeaders.Host = profile.Issuer.Authority;
        using var response = await http.CreateAsync(ApplicationHttpTests.Input(http.Now, ManagedCacheTestContext.Client));
        var test = new ManagedCacheTestContext(http, await ApplicationHttpTests.CreatedAsync(response));
        var (codeReads, codePublished, codeUnavailable) = await CodeAsync(test, catalogue, peer, token);
        var (refreshReads, refreshPublished, refreshUnavailable) = await CapacityRefresh.CheckAsync(test, catalogue, peer, token);
        var retained = await history.RequireRetainedAsync(journey.Lease.Runtime, token);
        output.WriteLine(Retained + JsonSerializer.Serialize(retained));
        output.WriteLine(Marker + JsonSerializer.Serialize(new
        {
            codeReads,
            codePublished,
            codeUnavailable,
            refreshReads,
            refreshPublished,
            refreshUnavailable
        }));
    }

    /// <summary>Use an approved human flow and require final replay to preserve the authorization while revoking linked output.</summary>
    private static async Task<(int, int, int)> CodeAsync(ManagedCacheTestContext test, CapacityCatalogue catalogue, HttpClient peer, CancellationToken token)
    {
        var flow = new ManagedTokenFlow(test);
        await flow.ApproveAsync();
        var code = await flow.CodeAsync();
        var before = await test.SnapshotAsync();
        var authorization = Assert.Single(before.Interactions).AuthorizationId!;
        Assert.Equal(0, await ManagedTokenEvidence.ExchangeAuditsAsync(test));
        var status = await ManagedTokenEvidence.AuthorizationStatusAsync(test, authorization);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, status);
        var published = 0;
        var unavailable = 0;
        var reads = await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            var responses = await CapacityRace.CompeteAsync(test, () => flow.ExchangeAsync(code), () => flow.ExchangeAsync(code, client: peer));
            using var primary = responses[0];
            using var secondary = responses[1];
            published = responses.Count(result => result.StatusCode == HttpStatusCode.OK);
            unavailable = responses.Count(result => result.StatusCode == HttpStatusCode.ServiceUnavailable);
            var after = await ManagedTokenRaceEvidence.RequireAsync(test, before, responses, liveClock: true);
            using var replay = await flow.ExchangeAsync(code);
            await ManagedTokenEvidence.ErrorAsync(replay, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
            await ManagedTokenRaceEvidence.RequireFinalReplayAsync(test, after);
            Assert.Equal(status, await ManagedTokenEvidence.AuthorizationStatusAsync(test, authorization));
        }, token);
        return (reads, published, unavailable);
    }
}
