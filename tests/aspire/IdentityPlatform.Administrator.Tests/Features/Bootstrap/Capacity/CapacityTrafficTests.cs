using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Run short authenticated diagnostics against independent HTTPS application hosts on both disposable stores.</summary>
[Collection("administrator-bootstrap")]
public sealed class CapacityTrafficTests(BootstrapFixture fixture, ITestOutputHelper output)
{
    private const string Callback = "/callback", Marker = "CAPACITY_READS ", Exchanges = "CAPACITY_EXCHANGE ";
    private const int PhaseSeconds = 2, Limit = 4;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Use genuine password, MFA, cookie and API credential validation with cookie-only timed reads and separate machine authentication.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_PopulatedPlatform_When_SchedulingAuthenticatedTraffic_Then_BothWarmPeersEnforceCurrentAuthority(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        await using var prepared = fixture.WithPreparation(PrepareAsync);
        var cookies = new CookieContainer();
        await using var http = await ApplicationHttpFixture.CreateAsync(prepared, provider, managed: true, distinctSites: true,
            sharedCookies: cookies, clock: new FactorClock(TimeProvider.System));
        var environment = http.Environment;
        var journey = environment.Issuer.Account.Journey;
        var profile = environment.Profile;
        await using var api = await ApplicationApiHost.CreateAsync(journey, provider, profile.Issuer, new Uri(profile.ClientUri, Callback).AbsoluteUri);
        using var endpoint = new BrowserHttpsEndpoint(ipAddress: true);
        await using var client = await environment.StartPeerAsync(endpoint, api.Address);
        using var peer = ApplicationHttpFixture.Client(endpoint.Address, cookies);
        await RequireAnonymousAsync(profile.ClientUri, token);
        await RequireAnonymousAsync(endpoint.Address, token);
        var requests = environment.TokenRequests;
        Assert.True(requests > 0);
        var catalogue = await CapacityCatalogue.LoadAsync(journey.Lease.Runtime, http.Browser, peer, token);
        await MeasureAsync(journey.Lease, Marker, new(PhaseSeconds, PhaseSeconds, 1, 0), catalogue.ReadAsync, token);
        Assert.Equal(requests, environment.TokenRequests);
        await ExchangesAsync(provider, http, token);
    }

    /// <summary>Use two independently hosted issuers sharing the original identity, signing keys and persistent authority.</summary>
    private async Task ExchangesAsync(string provider, ApplicationHttpFixture http, CancellationToken token)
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
        await machine.VerifyAsync(PhaseSeconds + PhaseSeconds, token);
    }

    /// <summary>Populate a pristine database before adding the real administrator, system registration and ceremony records.</summary>
    private static async Task PrepareAsync(BootstrapDatabase lease)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = lease.Runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await CapacityUsers.SeedAsync(db, CapacityUsers.Small, token);
        await CapacityApplications.SeedAsync(lease.Runtime, CapacityApplications.Small, token);
        var history = new CapacityHistory(CapacityUsers.Small);
        await history.SeedAsync(lease.Runtime, token);
        await history.VerifyAsync(lease.Runtime, token);
    }

    /// <summary>Both routes must reject access before the native login completes and prohibit response storage.</summary>
    private static async Task RequireAnonymousAsync(Uri address, CancellationToken token)
    {
        using var client = ApplicationHttpFixture.Client(address, new CookieContainer());
        using var response = await client.GetAsync(CapacityCatalogue.Path, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>Use an isolated observer and keep the one-per-second smoke profile explicitly diagnostic.</summary>
    private async Task MeasureAsync(BootstrapDatabase lease, string marker, CapacitySchedule schedule,
        Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token)
    {
        await using var owner = lease.Administrator.CreateAsyncScope();
        var db = owner.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.OpenConnectionAsync(token);
        var probe = new CapacityStorageProbe(db.Database.GetDbConnection(), db.Database.IsNpgsql());
        var driver = new CapacityDriver(schedule, TimeProvider.System, Limit, Timeout);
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
        Assert.All(run.Samples, sample => Assert.Equal(CapacityOutcome.Success, sample.Outcome));
    }
}
