using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using Microsoft.AspNetCore.WebUtilities;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercise the public PAR wire contract without exposing credential, reference or correlation values.</summary>
internal static class ManagedParEvidence
{
    private const string Option = "requirePar", Path = "/connect/par", Basic = "Basic", Cookie = "Set-Cookie";
    private const string Client = "client_id", Reference = "request_uri", Lifetime = "expires_in";
    private const int MaximumSeconds = 300;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Opt in through the protected browser creation API, preserving the ordinary fixture default.</summary>
    internal static string Registration(DateTimeOffset now, string client, string callback)
    {
        var input = JsonNode.Parse(ApplicationHttpTests.Input(now, client, callback))!.AsObject();
        input[Option] = true;
        return input.ToJsonString();
    }

    /// <summary>Require a native two-field JSON response without any browser state or redirect.</summary>
    internal static async Task<Dictionary<string, string>> PushAsync(ManagedCacheTestContext test, Dictionary<string, string> initial)
    {
        using var pushed = await SendAsync(test, initial, test.Secret);
        Assert.Equal(HttpStatusCode.Created, pushed.StatusCode);
        Assert.True(pushed.Headers.CacheControl?.NoStore);
        Assert.False(pushed.Headers.Contains(Cookie));
        Assert.Null(pushed.Headers.Location);
        using var body = JsonDocument.Parse(await pushed.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(new[] { Lifetime, Reference }, body.RootElement.EnumerateObject().Select(value => value.Name).Order().ToArray());
        Assert.InRange(body.RootElement.GetProperty(Lifetime).GetInt32(), 1, MaximumSeconds);
        var reference = body.RootElement.GetProperty(Reference).GetString()!;
        var prefix = OpenIddictConstants.RequestUris.Prefixes.Generic;
        Assert.True(reference.Length > prefix.Length && reference.StartsWith(prefix, StringComparison.Ordinal));
        return new Dictionary<string, string> { [Client] = test.ClientIdentifier, [Reference] = reference };
    }

    /// <summary>Probe the direct, Basic, native reference and expiry boundaries after completing real code exchange.</summary>
    internal static async Task RequireBoundariesAsync(ManagedCacheTestContext direct, ManagedCacheTestContext pushed, Dictionary<string, string> spent)
    {
        var request = NativeCacheFlow.Initial(NativeCacheProfile.Random(), pushed.ClientIdentifier, pushed.CallbackUri);
        var before = await ManagedJourneyEvidence.DigestAsync(pushed);
        using var replay = await pushed.SendAsync(spent);
        await InvalidAsync(replay);
        using var wrong = await SendAsync(pushed, request, NativeCacheProfile.Random());
        await ManagedTokenEvidence.ErrorAsync(wrong, HttpStatusCode.Unauthorized, OpenIddictConstants.Errors.InvalidClient);
        using var denied = await SendAsync(direct, ManagedCacheTestContext.Initial(), direct.Secret);
        await DeniedAsync(denied);
        using var nested = await SendAsync(pushed, new(request)
        {
            [Reference] = spent[Reference]
        }, pushed.Secret);
        await ManagedTokenEvidence.ErrorAsync(nested, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest);
        using var bypass = await pushed.SendAsync(request);
        await DirectDeniedAsync(bypass, pushed.CallbackUri);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(pushed));
        await BindOnceAsync(pushed, request);
        await CompeteAsync(pushed, request);
        await StaleAsync(pushed, request);
    }

    /// <summary>Require a bounded denial for an authenticated but unauthorized endpoint.</summary>
    private static async Task DeniedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains(Cookie));
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        Assert.False(json.RootElement.TryGetProperty(Reference, out _));
        Assert.True(json.RootElement.GetProperty(OpenIddictConstants.Parameters.Error).GetString() is
            OpenIddictConstants.Errors.UnauthorizedClient or OpenIddictConstants.Errors.InvalidRequest);
    }

    /// <summary>Direct access may return a local error or an error at the validated callback, never an interaction.</summary>
    private static async Task DirectDeniedAsync(HttpResponseMessage response, string callback)
    {
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            await ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest, local: true);
            return;
        }
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(response.Headers.Contains(Cookie));
        var location = response.Headers.Location!;
        Assert.True(location.GetLeftPart(UriPartial.Path) == callback);
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.True(query[OpenIddictConstants.Parameters.Error] == OpenIddictConstants.Errors.InvalidRequest);
        Assert.False(query.ContainsKey(OpenIddictConstants.Parameters.Code));
    }

    /// <summary>Reject overrides and reference tampering, then bind once and deny the same and a different browser.</summary>
    private static async Task BindOnceAsync(ManagedCacheTestContext test, Dictionary<string, string> request)
    {
        var resume = await PushAsync(test, request);
        using var altered = await test.SendAsync(new(resume)
        {
            [OpenIddictConstants.Parameters.State] = NativeCacheProfile.Random()
        });
        await ManagedTokenEvidence.ErrorAsync(altered, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest, local: true);
        using var tampered = await test.SendAsync(new(resume)
        {
            [Reference] = OpenIddictConstants.RequestUris.Prefixes.Generic + NativeCacheProfile.Random()
        });
        await InvalidAsync(tampered);
        using var valid = await test.SendAsync(resume);
        await ManagedHumanHttp.EntryAsync(valid, pushed: true);
        var bound = await ManagedJourneyEvidence.DigestAsync(test);
        using var repeat = await test.SendAsync(resume);
        await InvalidAsync(repeat);
        using var foreign = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = test.Http.IssuerClient.BaseAddress };
        var query = QueryHelpers.AddQueryString(NativeCacheProfile.Authorize, resume.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
        using var other = await foreign.GetAsync(query, Token);
        await InvalidAsync(other);
        Assert.Equal(bound, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Exactly one browser can enter when two present the same fresh reference concurrently.</summary>
    private static async Task CompeteAsync(ManagedCacheTestContext test, Dictionary<string, string> request)
    {
        var resume = await PushAsync(test, request);
        var query = QueryHelpers.AddQueryString(NativeCacheProfile.Authorize, resume.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
        using var foreign = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = test.Http.IssuerClient.BaseAddress };
        var first = test.SendAsync(resume);
        var second = foreign.GetAsync(query, Token);
        using var one = await first;
        using var two = await second;
        var winner = one.StatusCode == HttpStatusCode.Redirect ? one : two;
        var loser = winner == one ? two : one;
        await ManagedHumanHttp.EntryAsync(winner, pushed: true);
        if (loser.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            await ManagedCacheTestContext.UnavailableAsync(loser);
        }
        else
        {
            await InvalidAsync(loser);
        }
    }

    /// <summary>A disable and re-enable does not revive a push. Exact lifetime equality rejects an unused reference.</summary>
    private static async Task StaleAsync(ManagedCacheTestContext test, Dictionary<string, string> request)
    {
        const int disabled = 2;
        var stale = await PushAsync(test, request);
        await ManagedLifecycleJourneyTests.TransitionAsync(test, false, 1);
        await ManagedLifecycleJourneyTests.TransitionAsync(test, true, disabled);
        using var old = await test.SendAsync(stale);
        await InvalidAsync(old);
        var fresh = await PushAsync(test, request);
        var snapshot = await test.SnapshotAsync(applicationOnly: true);
        var latest = snapshot.Interactions.MaxBy(row => row.ApplicationRevision)!;
        Assert.Equal(MaximumSeconds, latest.ExpiresAt - latest.CreatedAt);
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        test.Http.Environment.Issuer.Account.Journey.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(latest.ExpiresAt);
        using var expired = await test.SendAsync(fresh);
        await InvalidAsync(expired);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Require only a sanitized issuer-local denial without browser state or user interaction.</summary>
    private static Task InvalidAsync(HttpResponseMessage response) =>
        ManagedTokenEvidence.ErrorAsync(response, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidToken, local: true);

    /// <summary>Use an isolated backchannel with no browser cookie or automatic redirect.</summary>
    private static async Task<HttpResponseMessage> SendAsync(ManagedCacheTestContext test, Dictionary<string, string> initial, string secret)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = test.Http.IssuerClient.BaseAddress
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        request.Headers.Authorization = new AuthenticationHeaderValue(Basic, Convert.ToBase64String(Encoding.UTF8.GetBytes(
            Uri.EscapeDataString(test.ClientIdentifier) + ':' + Uri.EscapeDataString(secret))));
        request.Content = new FormUrlEncodedContent(initial.Where(field => field.Key != Client));
        return await client.SendAsync(request, Token);
    }
}
