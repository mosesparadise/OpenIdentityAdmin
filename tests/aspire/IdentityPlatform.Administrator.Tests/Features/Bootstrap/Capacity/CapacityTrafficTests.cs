using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Run short authenticated diagnostics against independent HTTPS application hosts on both disposable stores.</summary>
[Collection("administrator-bootstrap")]
public sealed class CapacityTrafficTests(BootstrapFixture fixture, ITestOutputHelper output)
{
    private readonly CapacityCommit commits = new();
    private const string Callback = "/callback", Marker = "CAPACITY_READS ", Exchanges = "CAPACITY_EXCHANGE ";
    private const string Mixed = "CAPACITY_MIXED ", Overload = "CAPACITY_OVERLOAD ", Recovery = "CAPACITY_RECOVERY ";
    private const string TokenPath = "/connect/token", Retained = "CAPACITY_RETAINED ";
    private const int Concurrency = 16, Primary = 0;
    private const int PhaseSeconds = 2, Phases = 2, Streams = 2;
    private const int MaximumOffers = Phases * PhaseSeconds * Streams;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Use genuine password, MFA, cookie and API credential validation with cookie-only timed reads and separate machine authentication.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_PopulatedPlatform_When_SchedulingAuthenticatedTraffic_Then_BothWarmPeersEnforceCurrentAuthority(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        var history = CapacityHistory.Selected();
        await using var prepared = fixture.WithPreparation(history.PrepareAsync);
        var cookies = new CookieContainer();
        await using var http = await ApplicationHttpFixture.CreateAsync(prepared, provider, managed: true, distinctSites: true,
            sharedCookies: cookies, clock: new FactorClock(TimeProvider.System), configureIssuer: commits.Register, configureApi: commits.Register);
        var environment = http.Environment;
        var journey = environment.Issuer.Account.Journey;
        var profile = environment.Profile;
        await using var api = await ApplicationApiHost.CreateAsync(journey, provider, profile.Issuer, new Uri(profile.ClientUri, Callback).AbsoluteUri);
        using var endpoint = new BrowserHttpsEndpoint(ipAddress: true);
        await using var client = await environment.StartPeerAsync(endpoint, api.Address);
        using var peer = ApplicationHttpFixture.Client(endpoint.Address, cookies);
        peer.DefaultRequestHeaders.Host = profile.ClientUri.Authority;
        await RequireAnonymousAsync(profile.ClientUri, token);
        await RequireAnonymousAsync(endpoint.Address, token);
        var requests = environment.TokenRequests;
        Assert.True(requests > 0);
        var catalogue = await CapacityCatalogue.LoadAsync(journey.Lease.Runtime, http.Browser, peer, token);
        await MeasureAsync(journey.Lease, Marker, new(PhaseSeconds, PhaseSeconds, 1, 0), catalogue.ReadAsync, token);
        Assert.Equal(requests, environment.TokenRequests);
        await ExchangesAsync(provider, http, catalogue, token);
        await CapacityPermission.CheckAsync(http, peer, commits, output, token);
        var retained = await history.RequireRetainedAsync(journey.Lease.Runtime, token);
        output.WriteLine(Retained + JsonSerializer.Serialize(retained));
    }

    /// <summary>Use two independently hosted issuers sharing the original identity, signing keys and persistent authority.</summary>
    private async Task ExchangesAsync(string provider, ApplicationHttpFixture http, CapacityCatalogue catalogue, CancellationToken token)
    {
        var environment = http.Environment;
        var profile = environment.Profile;
        var journey = environment.Issuer.Account.Journey;
        using var endpoint = new BrowserHttpsEndpoint();
        await using var host = await BrowserIssuerHost.CreateHttpsAsync(journey, provider, profile.Registration,
            profile.ClientUri, endpoint, managed: true);
        using var primary = CapacityMachine.Transport(profile.Issuer);
        using var peer = CapacityMachine.Transport(endpoint.Address);
        peer.DefaultRequestHeaders.Host = profile.Issuer.Authority;
        var machine = await CapacityMachine.CreateAsync(http, primary, peer, token);
        var before = environment.TokenRequests;
        var previous = endpoint.TokenRequests;
        await MeasureAsync(journey.Lease, Exchanges, new(PhaseSeconds, PhaseSeconds, 0, 1), machine.ExchangeAsync, token);
        Assert.Equal(PhaseSeconds, environment.TokenRequests - before);
        Assert.Equal(PhaseSeconds, endpoint.TokenRequests - previous);
        var issued = PhaseSeconds + PhaseSeconds;
        await machine.VerifyAsync(issued, token);
        var pair = new Pair(environment, endpoint, catalogue, machine);
        issued = await MixedAsync(pair, Mixed, issued, token);
        var limiter = environment.IssuerServices.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter!;
        var request = new DefaultHttpContext();
        request.Request.Path = TokenPath;
        using (var permits = limiter.AttemptAcquire(request, Concurrency))
        {
            Assert.True(permits.IsAcquired);
            issued = await MixedAsync(pair, Overload, issued, token);
        }
        await MixedAsync(pair, Recovery, issued, token);
        await CapacityWithdrawal.CheckAsync(machine, catalogue, commits, primary, peer, output, token);
    }

    /// <summary>Send both streams on one clock and reconcile requests and committed artifacts after each stage.</summary>
    private async Task<int> MixedAsync(Pair pair, string marker, int issued, CancellationToken token)
    {
        var before = pair.Environment.TokenRequests;
        var previous = pair.Endpoint.TokenRequests;
        var schedule = new CapacitySchedule(PhaseSeconds, PhaseSeconds, 1, 1);
        var overloaded = marker == Overload;
        var run = await MeasureAsync(pair.Environment.Issuer.Account.Journey.Lease, marker, schedule,
            (offer, current) => offer.Stream == CapacityStream.Management ?
                pair.Catalogue.ReadAsync(offer, current) : pair.Machine.ExchangeAsync(offer, current), token, overloaded);
        Assert.Equal(PhaseSeconds, pair.Environment.TokenRequests - before);
        Assert.Equal(PhaseSeconds, pair.Endpoint.TokenRequests - previous);
        var exchanges = run.Samples.Where(sample => sample.Offer.Stream == CapacityStream.Exchange).ToArray();
        var reads = run.Samples.Where(sample => sample.Offer.Stream == CapacityStream.Management);
        Assert.Contains(reads, read => exchanges.Any(exchange => read.Started < exchange.Finished && exchange.Started < read.Finished));
        foreach (var phase in Enum.GetValues<CapacityPhase>())
        {
            RequirePair(reads, phase, false);
            RequirePair(exchanges, phase, overloaded);
        }
        var total = issued + (overloaded ? PhaseSeconds : PhaseSeconds + PhaseSeconds);
        await pair.Machine.VerifyAsync(total, token);
        return total;
    }

    /// <summary>Require one scheduled result per peer in each phase, including after releasing the primary limiter.</summary>
    private static void RequirePair(IEnumerable<CapacitySample> samples, CapacityPhase phase, bool overloaded)
    {
        const int Peer = 1;
        Assert.Collection(samples.Where(sample => sample.Offer.Phase == phase).OrderBy(sample => sample.Offer.Node),
            first =>
            {
                Assert.Equal(Primary, first.Offer.Node);
                Assert.Equal(overloaded ? CapacityOutcome.Throttled : CapacityOutcome.Success, first.Outcome);
            },
            second =>
            {
                Assert.Equal(Peer, second.Offer.Node);
                Assert.Equal(CapacityOutcome.Success, second.Outcome);
            });
    }

    /// <summary>Keep both authenticated routes, node counters and the native ID ledger across the entire rehearsal.</summary>
    private sealed record Pair(BrowserHttpsFixture Environment, BrowserHttpsEndpoint Endpoint, CapacityCatalogue Catalogue, CapacityMachine Machine);

    /// <summary>Both routes must reject anonymous access independently of the authenticated clients and prohibit response storage.</summary>
    private static async Task RequireAnonymousAsync(Uri address, CancellationToken token)
    {
        using var client = ApplicationHttpFixture.Client(address, new CookieContainer());
        using var response = await client.GetAsync(CapacityCatalogue.Path, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>Use an isolated observer and keep the one-per-second smoke profile explicitly diagnostic.</summary>
    private async Task<CapacityRun> MeasureAsync(BootstrapDatabase lease, string marker, CapacitySchedule schedule,
        Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token, bool overloaded = false)
    {
        await using var owner = lease.Administrator.CreateAsyncScope();
        var db = owner.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.OpenConnectionAsync(token);
        var probe = new CapacityStorageProbe(db.Database.GetDbConnection(), db.Database.IsNpgsql());
        var driver = new CapacityDriver(schedule, TimeProvider.System, MaximumOffers, Timeout);
        var (run, resources) = await CapacityResources.ObserveAsync(() => driver.RunAsync(operation, token), probe.ReadAsync, token);
        await run.Cleanup.WaitAsync(Timeout, token);
        var report = CapacityReport.From(run);
        output.WriteLine(marker + JsonSerializer.Serialize(new
        {
            report,
            resources
        }));
        Assert.True(resources.Complete);
        Assert.True(report.Drained);
        Assert.False(report.Cancelled);
        Assert.False(report.ReferenceSchedule);
        Assert.All(run.Samples, sample =>
        {
            var throttled = overloaded && sample.Offer.Stream == CapacityStream.Exchange && sample.Offer.Node == Primary;
            Assert.Equal(throttled ? CapacityOutcome.Throttled : CapacityOutcome.Success, sample.Outcome);
        });
        return run;
    }
}
