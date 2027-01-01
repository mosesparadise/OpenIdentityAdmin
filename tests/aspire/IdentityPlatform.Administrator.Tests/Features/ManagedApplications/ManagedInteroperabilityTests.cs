using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercise the native managed issuer over HTTPS using independent wire expectations.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedInteroperabilityTests(BootstrapFixture fixture)
{
    private const string Discovery = "/.well-known/openid-configuration", MetadataAlias = "/.well-known/oauth-authorization-server";
    private const string TokenPath = "/connect/token", Keys = "/connect/jwks", Authorize = "/connect/authorize";
    private const string Device = "/connect/device", Verify = "/connect/verify", Logout = "/connect/end-session";
    private const string UserInfo = "/connect/userinfo", Push = "/connect/par", Revoke = "/connect/revoke", Inspect = "/connect/introspect";
    private const string Json = "application/json", Empty = "{}", Cookie = "Set-Cookie";
    private const string Error = "error", Invalid = "invalid_request", Description = "error_description";
    private const string Message = "The request could not be completed.", ResponseType = "response_type";
    private const string Implicit = "token", Hybrid = "code id_token", Grant = "grant_type", Password = "password";
    private const string UserName = "username", Synthetic = "synthetic", Unsupported = "unsupported_response_type";
    private const string Denied = "Too many sign-in requests. Wait a minute and try again.";
    private const int Concurrency = 16;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Check the default issuer, public keys and the independently composed optional refresh profile.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ManagedIssuer_When_Discovered_Then_OnlyEnabledCapabilitiesArePublished(string provider)
    {
        await using (var test = await ManagedCacheTestContext.CreateAsync(fixture, provider))
        {
            var client = test.Http.IssuerClient;
            await ManagedDiscovery.VerifyAsync(client, Discovery, refresh: false);
            await ManagedDiscovery.VerifyAsync(client, MetadataAlias, refresh: false);
            await ManagedDiscovery.VerifyKeysAsync(client, Keys);
            await ManagedDiscovery.RunConfigPlanAsync(client, provider);
        }
        await using (var pilot = await BrowserPilotClient.CreateAsync())
        await using (var combined = await ApplicationHttpFixture.CreateAsync(fixture, provider, pilot: pilot))
        {
            await ManagedDiscovery.VerifyCombinedAsync(combined.IssuerClient, Discovery);
        }
        await using var offline = await ManagedCacheTestContext.CreateAsync(fixture, provider, ManagedOfflineTests.Enable);
        await ManagedDiscovery.VerifyAsync(offline.Http.IssuerClient, Discovery, refresh: true);
        await ManagedDiscovery.VerifyAsync(offline.Http.IssuerClient, MetadataAlias, refresh: true);
    }

    /// <summary>Reject wrong methods, JSON bodies and unsupported grants without a cookie, redirect or durable effect.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_DisallowedTransportOrGrant_When_Requested_Then_NoAuthorityChanges(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        foreach (var path in new[] { TokenPath, Push, Device, Revoke, Inspect, UserInfo, Verify, Logout, Authorize, Keys, Discovery, MetadataAlias })
        {
            using var wrong = new HttpRequestMessage(HttpMethod.Put, path);
            using var json = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = new StringContent(Empty, System.Text.Encoding.UTF8, Json)
            };
            await RejectAsync(test.Http.IssuerClient, path, wrong);
            await RejectAsync(test.Http.IssuerClient, path, json);
        }
        foreach (var path in new[] { TokenPath, Push, Device, Revoke, Inspect, Logout })
        {
            using var get = new HttpRequestMessage(HttpMethod.Get, path);
            await RejectAsync(test.Http.IssuerClient, path, get);
        }
        foreach (var responseType in new[] { Implicit, Hybrid })
        {
            var query = ManagedCacheTestContext.Initial();
            query[ResponseType] = responseType;
            using var response = await test.SendAsync(query);
            await ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, Unsupported, local: true);
        }
        using var password = await new ManagedTokenFlow(test).SendTokenAsync(new Dictionary<string, string>
        {
            [Grant] = Password,
            [UserName] = Synthetic,
            [Password] = Synthetic
        });
        RequireLocal(password, HttpStatusCode.BadRequest);
        await RequireJsonAsync(password, TokenPath);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Hold the real sixteen slots and prove forwarding headers cannot change issuer authority or bypass rejection.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_AccountCapacityHeld_When_ForwardingIsSpoofed_Then_ProtocolAndDiscoveryAreLimited(string provider)
    {
        var clock = new IssuerAdmissionClock();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock.Configure, clock: new FactorClock(TimeProvider.System));
        var client = test.Http.IssuerClient;
        var paths = new[] { Discovery, MetadataAlias, Keys, TokenPath, Device };
        clock.LeaveAttempts(paths.Length);
        var limiter = test.Http.Environment.IssuerServices.GetRequiredService<IOptions<RateLimiterOptions>>().Value.GlobalLimiter!;
        var context = new DefaultHttpContext();
        context.Request.Path = TokenPath;
        using (var lease = limiter.AttemptAcquire(context, Concurrency))
        {
            Assert.True(lease.IsAcquired);
            foreach (var path in paths)
            {
                using var request = ManagedDiscovery.Forwarded(path);
                using var response = await client.SendAsync(request, Token);
                RequireLocal(response, HttpStatusCode.TooManyRequests);
                Assert.Equal(Denied, await response.Content.ReadAsStringAsync(Token));
            }
        }
        using var held = await client.GetAsync(Discovery, Token);
        RequireLocal(held, HttpStatusCode.TooManyRequests);
        Assert.Equal(Denied, await held.Content.ReadAsStringAsync(Token));
        clock.Advance();
        await ManagedDiscovery.VerifyAsync(client, Discovery, refresh: false);
        using var invalid = ManagedDiscovery.Forwarded(TokenPath);
        await RejectAsync(client, TokenPath, invalid);
        await ManagedAdmissionEvidence.RequireAsync(test, clock, provider);
    }

    /// <summary>Use the last protected attempt for valid discovery and require the same fixed denial on the next request.</summary>
    internal static async Task ConsumeDiscoveryAsync(HttpClient client, BrowserHttpsFixture environment)
    {
        using var success = await client.GetAsync(Discovery, Token);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        await environment.JoinIssuerAsync();
        using var denied = await client.GetAsync(Discovery, Token);
        RequireLocal(denied, HttpStatusCode.TooManyRequests);
        Assert.Equal(Denied, await denied.Content.ReadAsStringAsync(Token));
    }

    /// <summary>Distinguish endpoint-specific JSON, bearer, metadata and browser errors without accepting arbitrary error fields.</summary>
    private static async Task RejectAsync(HttpClient client, string path, HttpRequestMessage request)
    {
        using var response = await client.SendAsync(request, Token);
        if (path is Keys or Discovery or MetadataAlias)
        {
            RequireLocal(response, HttpStatusCode.MethodNotAllowed);
            Assert.Equal(HttpMethod.Get.Method, Assert.Single(response.Content.Headers.Allow));
            return;
        }
        RequireLocal(response, HttpStatusCode.BadRequest);
        if (path == Authorize)
        {
            await ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, Invalid, local: true);
            return;
        }
        if (path == UserInfo)
        {
            await ManagedUserInfoTransportTests.ErrorAsync(response, HttpStatusCode.BadRequest, Invalid);
            return;
        }
        if (path is Logout or Verify)
        {
            Assert.Empty(await response.Content.ReadAsByteArrayAsync(Token));
            return;
        }
        await RequireJsonAsync(response, path);
    }

    /// <summary>Check the exact OAuth error object including field multiplicity and sanitized description.</summary>
    private static async Task RequireJsonAsync(HttpResponseMessage response, string path)
    {
        Assert.Equal(Json, response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        var fields = json.RootElement.EnumerateObject().Select(value => value.Name).Order(StringComparer.Ordinal);
        Assert.Equal(path is TokenPath or Push ? new[] { Error, Description } : [Error], fields);
        Assert.Equal(Invalid, json.RootElement.GetProperty(Error).GetString());
        if (path is TokenPath or Push)
        {
            Assert.Equal(Message, json.RootElement.GetProperty(Description).GetString());
        }
    }

    /// <summary>Forbid redirects, cookies and cacheable responses on local errors.</summary>
    private static void RequireLocal(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains(Cookie));
        Assert.True(response.Headers.CacheControl?.NoStore);
    }
}
