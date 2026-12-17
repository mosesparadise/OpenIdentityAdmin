using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercise native RP logout over HTTPS with a real registered client, browser and issued ID token.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedLogoutTests(BootstrapFixture fixture)
{
    private const string Destination = "https://managed.example.test/signed-out";
    private const string Endpoint = "/connect/end-session", Return = "post_logout_redirect_uri", Option = "postLogoutRedirectUri";
    private const string Decision = "decision", Confirm = "confirm", Cancel = "cancel";
    private const string Confirmation = "confirmation", State = "state", Hint = "id_token_hint", Client = "client_id";
    private const string Discovery = "/.well-known/openid-configuration";
    private const string Metadata = "end_session_endpoint";
    private const string ForeignOrigin = "https://foreign.example.test";
    private const string Marker = "signed-out";
    private const string Origin = "Origin";
    private const string CsrfHeader = "RequestVerificationToken";
    private const string Identity = "id_token";
    private const string AccessField = "access_token";
    private const string Button = "Sign out this issuer session";
    private const string CancelText = "Cancel";
    private const string Event = "managed-session-ended";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Prove invalid requests leave the session usable and only the protected issuer decision ends it once.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_RegisteredWebSession_When_ConfirmedByOriginalBrowser_Then_OnlyStateReturnsOnce(string provider)
    {
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true);
        var test = await RegisterAsync(http);
        var browser = http.IssuerClient;
        using var metadata = JsonDocument.Parse(await browser.GetStringAsync(Discovery, Token));
        Assert.Equal(new Uri(browser.BaseAddress!, Endpoint).AbsoluteUri, metadata.RootElement.GetProperty(Metadata).GetString());
        var (query, access) = await IssueAsync(test);
        var authority = await ManagedHumanEvidence.AuthorityAsync(test);
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        await DenialsAsync(browser, query);
        var form = await ReviewAsync(browser, query);
        await RequireCancellationAsync(browser, form);
        using var forged = await BrowserIssuerHttp.PostAsync(browser, Endpoint, form, ForeignOrigin);
        Denied(forged);
        var changed = new Dictionary<string, string>(form) { [AdministratorJourney.Antiforgery] = NativeCacheProfile.Random() };
        using var csrf = await BrowserIssuerHttp.PostAsync(browser, Endpoint, changed);
        Assert.Equal(HttpStatusCode.BadRequest, csrf.StatusCode);
        Denied(csrf);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
        using var current = await ManagedConsentTest.ReadAsync(test, access);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        using var response = await BrowserIssuerHttp.PostAsync(browser, Endpoint, form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True(response.Headers.Location?.AbsoluteUri == QueryHelpers.AddQueryString(Destination, State, query[State]!));
        using var replay = await BrowserIssuerHttp.PostAsync(browser, Endpoint, form);
        Denied(replay);
        using var ended = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(ended);
        Assert.Equal(authority, await ManagedHumanEvidence.AuthorityAsync(test));
        await using var scope = http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Event, Token));
        Assert.Equal(Marker, Assert.Single((await test.SnapshotAsync()).Interactions).BrowserDigest);
    }

    /// <summary>Cross-site RP POST can request review only. Two simultaneous issuer decisions have a single winner.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_PostInitiation_When_ConfirmationsRace_Then_OneBrowserSessionEnds(string provider)
    {
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true);
        var test = await RegisterAsync(http);
        var (query, _) = await IssueAsync(test);
        var browser = http.IssuerClient;
        var fields = query.ToDictionary(pair => pair.Key, pair => pair.Value!);
        var origin = new Uri(Destination).GetLeftPart(UriPartial.Authority);
        using var other = ApplicationHttpFixture.Client(browser.BaseAddress!, new CookieContainer());
        using var crossSite = await BrowserIssuerHttp.PostAsync(other, Endpoint, fields, origin);
        var foreign = await FieldsAsync(crossSite, query);
        using var denied = await BrowserIssuerHttp.PostAsync(other, Endpoint, foreign);
        Denied(denied);
        using var page = await BrowserIssuerHttp.PostAsync(browser, Endpoint, fields, origin);
        var decision = await FieldsAsync(page, query);
        await RequireUnrelatedBrowserAsync(test, other, query);
        var both = await Task.WhenAll(BrowserIssuerHttp.PostAsync(browser, Endpoint, decision), BrowserIssuerHttp.PostAsync(browser, Endpoint, decision));
        using var winner = Assert.Single(both, result => result.StatusCode == HttpStatusCode.Redirect);
        using var loser = Assert.Single(both, result => result.StatusCode != HttpStatusCode.Redirect);
        Denied(loser);
        await using var scope = http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Event, Token));
    }

    /// <summary>Verify the review cannot be used from another valid managed browser or after the original deadline.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ReviewedSession_When_PageOrAuditFailsOrSessionExpires_Then_NoReturnOrSignOut(string provider)
    {
        var fault = new ManagedLogoutFault();
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true, configureIssuer: fault.Configure);
        var test = await RegisterAsync(http);
        var (query, _) = await IssueAsync(test);
        var browser = http.IssuerClient;
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        fault.InjectRedirect = true;
        using var altered = await browser.GetAsync(QueryHelpers.AddQueryString(Endpoint, query), Token);
        await IssuerLogoutTests.RequireUnavailableAsync(altered);
        Assert.True(fault.Changed);
        var form = await ReviewAsync(browser, query);
        fault.FailAudit = true;
        using var failed = await BrowserIssuerHttp.PostAsync(browser, Endpoint, form);
        await IssuerLogoutTests.RequireUnavailableAsync(failed);
        Assert.True(fault.Failed);
        http.Environment.Issuer.Account.Journey.Clock.Now = DateTimeOffset.FromUnixTimeSeconds(Assert.Single((await test.SnapshotAsync()).Interactions).ExpiresAt);
        using var expired = await BrowserIssuerHttp.PostAsync(browser, Endpoint, form);
        Denied(expired);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }

    /// <summary>Use a second, issuer-created browser proof instead of relying on missing-cookie rejection alone.</summary>
    private static async Task RequireUnrelatedBrowserAsync(ManagedCacheTestContext test, HttpClient other, Dictionary<string, string?> query)
    {
        using var start = await other.GetAsync(QueryHelpers.AddQueryString(NativeCacheProfile.Authorize,
            ManagedCacheTestContext.Initial().Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value))), Token);
        _ = await test.ResumeAsync(start);
        using var denied = await other.GetAsync(QueryHelpers.AddQueryString(Endpoint, query), Token);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        Denied(denied);
    }

    /// <summary>Require explicit cancellation to finish locally and reject ambiguity between header and form proofs.</summary>
    private static async Task RequireCancellationAsync(HttpClient browser, Dictionary<string, string> form)
    {
        var cancel = new Dictionary<string, string>(form) { [Decision] = Cancel };
        using var cancelled = await BrowserIssuerHttp.PostAsync(browser, Endpoint, cancel);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Null(cancelled.Headers.Location);
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = new FormUrlEncodedContent(form) };
        request.Headers.Add(Origin, browser.BaseAddress!.GetLeftPart(UriPartial.Authority));
        request.Headers.Add(CsrfHeader, form[AdministratorJourney.Antiforgery]);
        using var conflict = await browser.SendAsync(request, Token);
        Denied(conflict);
    }

    /// <summary>Opt in explicitly through the protected browser API.</summary>
    private static async Task<ManagedCacheTestContext> RegisterAsync(ApplicationHttpFixture http)
    {
        var input = JsonNode.Parse(ApplicationHttpTests.Input(http.Now, ManagedCacheTestContext.Client, ManagedCacheTestContext.Callback))!.AsObject();
        input[Option] = Destination;
        using var created = await http.CreateAsync(input.ToJsonString());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receipt = await ApplicationHttpTests.CreatedAsync(created);
        using var details = await http.Browser.GetAsync(ApplicationHttpTests.Path(receipt.Application.Id), Token);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        using var body = JsonDocument.Parse(await details.Content.ReadAsByteArrayAsync(Token));
        Assert.Equal(Destination, body.RootElement.GetProperty(Option).GetString());
        return new ManagedCacheTestContext(http, receipt);
    }

    /// <summary>Use the actual returned identity credential without rendering it in test diagnostics.</summary>
    private static async Task<(Dictionary<string, string?> Request, string Access)> IssueAsync(ManagedCacheTestContext test)
    {
        var flow = new ManagedTokenFlow(test);
        await flow.ApproveAsync();
        using var response = await flow.ExchangeAsync(await flow.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        return (new Dictionary<string, string?>
        {
            [Client] = test.ClientIdentifier,
            [Hint] = body.RootElement.GetProperty(Identity).GetString(),
            [Return] = Destination,
            [State] = NativeCacheProfile.Random()
        }, body.RootElement.GetProperty(AccessField).GetString()!);
    }

    /// <summary>Require an inert, credential-free page and the two issuer-generated proofs.</summary>
    private static async Task<Dictionary<string, string>> ReviewAsync(HttpClient browser, Dictionary<string, string?> query)
    {
        using var page = await browser.GetAsync(QueryHelpers.AddQueryString(Endpoint, query), Token);
        return await FieldsAsync(page, query);
    }

    /// <summary>Require the same credential-free, protected page for either initiation method.</summary>
    private static async Task<Dictionary<string, string>> FieldsAsync(HttpResponseMessage page, Dictionary<string, string?> query)
    {
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.True(page.Headers.CacheControl?.NoStore);
        BrowserFormHeaders.Logout(page, new Uri(Destination));
        var html = await page.Content.ReadAsStringAsync(Token);
        Assert.False(html.Contains(query[Hint]!, StringComparison.Ordinal));
        Assert.True(html.Contains(Button, StringComparison.Ordinal) && html.Contains(CancelText, StringComparison.Ordinal));
        Assert.True(html.Contains(Destination, StringComparison.Ordinal) && html.Contains(query[Client]!, StringComparison.Ordinal));
        var form = new[] { Confirmation, AdministratorJourney.Antiforgery }.ToDictionary(name => name, name => AdministratorJourney.Input(html, name));
        form.Add(Decision, Confirm);
        return form;
    }

    /// <summary>Reject a different browser, modified hint, sign-in callback, case alias and unknown client.</summary>
    private static async Task DenialsAsync(HttpClient browser, Dictionary<string, string?> query)
    {
        using var other = ApplicationHttpFixture.Client(browser.BaseAddress!, new CookieContainer());
        using var foreign = await other.GetAsync(QueryHelpers.AddQueryString(Endpoint, query), Token);
        Denied(foreign);
        foreach (var (key, value) in new[] { (Hint, NativeCacheProfile.Random()), (Return, ManagedCacheTestContext.Callback),
            (Return, Destination.ToUpperInvariant()), (Client, NativeCacheProfile.Random()) })
        {
            var altered = new Dictionary<string, string?>(query) { [key] = value };
            using var denied = await browser.GetAsync(QueryHelpers.AddQueryString(Endpoint, altered), Token);
            Denied(denied);
        }
    }

    /// <summary>Never follow a caller-provided destination after rejection.</summary>
    private static void Denied(HttpResponseMessage response)
    {
        Assert.True(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.ServiceUnavailable);
        Assert.Null(response.Headers.Location);
    }
}
