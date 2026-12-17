using System.Data.Common;
using System.Diagnostics;
using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Measures the time from a selected durable withdrawal to complete HTTP denial at two warm independent issuers.</summary>
internal sealed class ConsentCommitObservation : DbTransactionInterceptor
{
    private const int LimitSeconds = 5;
    private const string Report = "Withdrawal to both issuer denials on {0} took {1} ms.";
    private const string Event = "grant-revoked-account-request";
    internal string? Authorization
    {
        get; set;
    }
    private string? target;
    private long committed;

    /// <summary>Record the exact asynchronous commit for the explicit replacement, excluding registration, designation and preview.</summary>
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData data, CancellationToken cancellationToken = default)
    {
        if (target is not null && (Authorization is null ? data.Context!.ChangeTracker.Entries<ApplicationConsentPolicy>()
            .Any(row => row.Entity.ApplicationId == target && row.Entity.Mode == ConsentRules.Explicit) :
            data.Context!.ChangeTracker.Entries<SecurityAuditIntent>().Any(row => row.Entity.TargetId == Authorization && row.Entity.Event == Event)))
        {
            Assert.Equal(0, Interlocked.CompareExchange(ref committed, Stopwatch.GetTimestamp(), 0));
        }
        return Task.CompletedTask;
    }

    /// <summary>Prove the same token is valid at both endpoints before timing, retaining independent clocks and actual TLS validation.</summary>
    internal async Task WithdrawAsync(ManagedCacheTestContext test, string provider, string access, Func<Task<HttpResponseMessage>> withdraw, Action<IServiceCollection>? configure = null)
    {
        var environment = test.Http.Environment;
        var journey = environment.Issuer.Account.Journey;
        using var endpoint = new BrowserHttpsEndpoint();
        var clock = new FactorClock(TimeProvider.System);
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(journey, provider, environment.Profile.Registration,
            environment.Profile.ClientUri, endpoint, configure: services =>
            {
                configure?.Invoke(services);
                services.AddSingleton<TimeProvider>(clock);
            }, managed: true);
        Assert.Same(clock, peer.Services.GetRequiredService<TimeProvider>());
        Assert.NotSame(clock, journey.Clock);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = endpoint.Address };
        client.DefaultRequestHeaders.Host = environment.Profile.Issuer.Authority;
        await CheckAsync(test, access, client, true);
        target = test.Id;
        using var saved = await withdraw();
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var start = Volatile.Read(ref committed);
        Assert.NotEqual(0, start);
        await CheckAsync(test, access, client, false);
        var elapsed = Stopwatch.GetElapsedTime(start);
        TestContext.Current.TestOutputHelper?.WriteLine(Report, provider, elapsed.TotalMilliseconds);
        Assert.True(elapsed <= TimeSpan.FromSeconds(LimitSeconds));
    }

    /// <summary>Read both responses concurrently and check the exact success projection or the empty bearer challenge.</summary>
    internal static Task CheckAsync(ManagedCacheTestContext test, string access, HttpClient peer, bool allowed) =>
        Task.WhenAll(CheckHostAsync(test, access, test.Http.IssuerClient, allowed), CheckHostAsync(test, access, peer, allowed));

    /// <summary>Dispose each HTTP response even when the other issuer fails its independent assertion.</summary>
    private static async Task CheckHostAsync(ManagedCacheTestContext test, string access, HttpClient client, bool allowed)
    {
        using var response = await ManagedConsentTest.ReadAsync(test, access, client: client);
        if (allowed)
        {
            await ManagedConsentTest.RequireAsync(response, test.Http.Environment.Issuer.Account.ActorId, email: null, verified: false);
        }
        else
        {
            await ManagedConsentTest.DeniedAsync(response);
        }
    }
}
