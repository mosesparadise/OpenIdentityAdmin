using System.Net;
using System.Net.Http.Json;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Exercise a genuine browser session, API bearer and a single disposable managed registration.</summary>
internal static class DashboardHttpJourney
{
    private const int SuccessfulChecks = 2;
    private const string Api = "/api/v1/configuration-health", Browser = "/bff" + Api, Filter = "?application=";
    private const string Suffix = "/evaluations", Body = """{"confirmed":true}""", Broken = """["http://client.example.test/unsafe"]""";
    private const string Event = "ApplicationConfigurationEvaluated", Unsafe = "UnsafeRedirect";
    private const string Permission = "configuration.evaluate", Read = "configuration.read";

    /// <summary>Verify atomic failure, correction, replay, lease contention and current grant withdrawal.</summary>
    internal static async Task VerifyAsync(ApplicationHttpFixture test, string id, ApplicationWriteFault fault)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var native = db.Set<OpenIddictEntityFrameworkCoreApplication>().Where(row => row.Id == id);
        var redirects = await native.Select(row => row.RedirectUris).SingleAsync(token);
        await RequireConflictAsync(test, db, id, token);
        var initial = await ReadAsync(test, id);
        Assert.Equal(Guid.Empty, initial.Revision);
        Assert.Null(initial.CompletedAt);
        await native.ExecuteUpdateAsync(change => change.SetProperty(row => row.RedirectUris, Broken), token);
        fault.Armed = true;
        await CheckAsync(test, initial, HttpStatusCode.ServiceUnavailable);
        Assert.True(fault.Fired);
        Assert.False(await db.Set<ConfigurationJob>().AnyAsync(row => row.ApplicationId == id, token));
        Assert.False(await db.Set<ConfigurationIssue>().AnyAsync(row => row.ApplicationId == id, token));
        var events = db.Set<SecurityAuditIntent>().Where(row => row.Event == Event && row.TargetId == id);
        Assert.False(await events.AnyAsync(token));
        await CheckAsync(test, initial, HttpStatusCode.OK);
        await CheckAsync(test, initial, HttpStatusCode.PreconditionFailed);
        var observed = await ReadAsync(test, id);
        Assert.Contains(observed.Issues, issue => issue.Reason == Unsafe && issue.ResolvedAt is null);
        Assert.NotNull((await events.SingleAsync(token)).ActorId);
        await native.ExecuteUpdateAsync(change => change.SetProperty(row => row.RedirectUris, redirects), token);
        await CheckAsync(test, observed, HttpStatusCode.OK);
        var corrected = await ReadAsync(test, id);
        Assert.Contains(corrected.Issues, issue => issue.Reason == Unsafe && issue.ResolvedAt.HasValue);
        await RequirePermissionsAsync(test, corrected);
        Assert.Equal(SuccessfulChecks, await events.CountAsync(token));
    }

    /// <summary>Claim a first evaluation at the current instant and isolate the disposable lease before the write scenarios.</summary>
    private static async Task RequireConflictAsync(ApplicationHttpFixture test, PlatformDbContext db, string id, CancellationToken token)
    {
        var claim = await ConfigurationEvaluation.ClaimAsync(db, id, test.Now.ToUnixTimeSeconds(), token);
        Assert.NotNull(claim);
        var active = await ReadAsync(test, id);
        Assert.Equal(claim.Revision, active.Revision);
        await CheckAsync(test, active, HttpStatusCode.Conflict);
        db.ChangeTracker.Clear();
        Assert.Equal(1, await db.Set<ConfigurationJob>().Where(row => row.ApplicationId == id && row.Revision == claim.Revision).ExecuteDeleteAsync(token));
    }

    /// <summary>Withdraw each permission independently on the original bearer using the exact authenticated role.</summary>
    private static async Task RequirePermissionsAsync(ApplicationHttpFixture test, DashboardItem item)
    {
        await ProtectedDocumentHttpTests.SetGrantsAsync(test, [Read]);
        await CheckAsync(test, item, HttpStatusCode.Forbidden);
        Assert.Equal(item.Revision, (await ReadAsync(test, item.ApplicationId)).Revision);
        await ProtectedDocumentHttpTests.SetGrantsAsync(test, [Permission]);
        await CheckAsync(test, item, HttpStatusCode.Forbidden);
        using var denied = await test.DirectGetAsync(Api + Filter + item.ApplicationId);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }

    /// <summary>Use an independent browser path and require exact target binding.</summary>
    private static async Task<DashboardItem> ReadAsync(ApplicationHttpFixture test, string id)
    {
        using var response = await test.CatalogueAsync(HttpMethod.Get, Browser + Filter + id, direct: false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var page = await response.Content.ReadFromJsonAsync<DashboardPage>(TestContext.Current.CancellationToken);
        var item = Assert.Single(page!.Items);
        Assert.Equal(id, item.ApplicationId);
        return item;
    }

    /// <summary>Acquire application-purpose proof and submit exactly one explicitly selected observation.</summary>
    private static async Task CheckAsync(ApplicationHttpFixture test, DashboardItem item, HttpStatusCode expected)
    {
        var path = Browser + '/' + item.ApplicationId + Suffix;
        var version = $"\x22{item.ApplicationId}.{item.Revision:D}\x22";
        using var response = await test.CatalogueAsync(HttpMethod.Post, path, Body, version, direct: false, csrf: await test.TokenAsync());
        Assert.Equal(expected, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        if (expected == HttpStatusCode.OK)
        {
            var result = await response.Content.ReadFromJsonAsync<EvaluationReceipt>(TestContext.Current.CancellationToken);
            Assert.Equal(item.ApplicationId, result?.ApplicationId);
        }
    }
}
