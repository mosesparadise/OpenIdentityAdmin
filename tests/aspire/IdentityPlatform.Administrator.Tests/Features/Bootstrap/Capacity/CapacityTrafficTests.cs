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
    private const string Callback = "/callback", Marker = "CAPACITY_READS ";
    private const int PhaseSeconds = 2, Limit = 4;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Use genuine password, MFA, cookie and API credential validation without timed login work or bearer extraction.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_PopulatedPlatform_When_SchedulingAuthenticatedTraffic_Then_BothWarmPeersEnforceCurrentAuthority(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        await using var prepared = fixture.WithPreparation(PrepareAsync);
        await using var environment = await BrowserHttpsFixture.CreateAsync(prepared, provider, applications: true, distinctSites: true,
            clock: new FactorClock(TimeProvider.System));
        var journey = environment.Issuer.Account.Journey;
        var profile = environment.Profile;
        await using var api = await ApplicationApiHost.CreateAsync(journey, provider, profile.Issuer, new Uri(profile.ClientUri, Callback).AbsoluteUri);
        using var endpoint = new BrowserHttpsEndpoint(ipAddress: true);
        await using var client = await environment.StartPeerAsync(endpoint, api.Address);
        var cookies = new CookieContainer();
        using var primary = ApplicationHttpFixture.Client(profile.ClientUri, cookies);
        using var peer = ApplicationHttpFixture.Client(endpoint.Address, cookies);
        using var issuer = ApplicationHttpFixture.Client(profile.Issuer, cookies);
        await RequireAnonymousAsync(primary, token);
        await RequireAnonymousAsync(peer, token);
        await ApplicationHttpFixture.SignInBrowserAsync(environment, primary, issuer, journey.Lease.Username, journey.Lease.Password,
            () => IssuerContinuationProviderFixture.UnusedCodeAsync(journey));
        var requests = environment.TokenRequests;
        Assert.True(requests > 0);
        var catalogue = await CapacityCatalogue.LoadAsync(journey.Lease.Runtime, primary, peer, token);
        await MeasureAsync(catalogue, journey.Lease, token);
        Assert.Equal(requests, environment.TokenRequests);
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
    private static async Task RequireAnonymousAsync(HttpClient client, CancellationToken token)
    {
        using var response = await client.GetAsync(CapacityCatalogue.Path, token);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>Use an isolated observer and keep the one-per-second smoke profile explicitly diagnostic.</summary>
    private async Task MeasureAsync(CapacityCatalogue catalogue, BootstrapDatabase lease, CancellationToken token)
    {
        await using var owner = lease.Administrator.CreateAsyncScope();
        var db = owner.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.OpenConnectionAsync(token);
        var probe = new CapacityStorageProbe(db.Database.GetDbConnection(), db.Database.IsNpgsql());
        var schedule = new CapacitySchedule(PhaseSeconds, PhaseSeconds, 1, 0);
        var driver = new CapacityDriver(schedule, TimeProvider.System, Limit, Timeout);
        var (run, resources) = await CapacityResources.ObserveAsync(() => driver.RunAsync(catalogue.ReadAsync, token), probe.ReadAsync, token);
        await run.Cleanup.WaitAsync(Timeout, token);
        var report = CapacityReport.From(run);
        output.WriteLine(Marker + JsonSerializer.Serialize(new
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
