using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Posts the actual issuer forms over HTTPS and retains only native browser cookies for the selected host.</summary>
internal sealed class OrdinarySessionBrowser : IDisposable
{
    internal const string Home = "/account", Login = "/account/sign-in", Logout = "/account/sign-out";
    internal const string CookieName = "__Host-ordinary-account", Proof = "__RequestVerificationToken", Confirmation = "Confirmation";
    private const string Stale = "Your session is no longer available.", Denied = "We couldn’t verify your account details.";
    private const string Username = "Username", Password = "Password", Origin = "Origin", Root = "/";
    private const string SameSite = "samesite=strict", SetCookie = "Set-Cookie", Query = "?returnUrl=%2Fother";
    private const string MissingOwner = "The issuer did not render the expected owner.", Lost = "The issuer did not report the loss of this session.";
    private const string MissingFailure = "Expected the generic credential failure.";
    private readonly HttpClient client;
    private readonly CookieContainer cookies;
    private readonly Uri origin;

    /// <summary>Allows the same public issuer authority to reach a separately hosted replica backed by the shared database.</summary>
    internal OrdinarySessionBrowser(Uri endpoint, Uri origin, CookieContainer? cookies = null)
    {
        this.origin = origin;
        this.cookies = cookies ?? new();
        client = IssuerEnvironment.CreateBrowserClient(this.cookies, autoRedirect: false);
        client.BaseAddress = endpoint;
        client.DefaultRequestHeaders.Host = origin.Authority;
    }

    /// <summary>Validates the status of an account page without disclosing any private response details.</summary>
    internal async Task RequireStatusAsync(string path, HttpStatusCode status)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(status, response.StatusCode);
    }

    /// <summary>Reads the authenticated page without disclosing its private body if an assertion fails.</summary>
    internal async Task RequireHomeAsync(string username)
    {
        using var result = await client.GetAsync(Home, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(await ContainsAsync(result, username), MissingOwner);
        Assert.True(result.Headers.CacheControl?.NoStore == true);
    }

    /// <summary>Requires the unavailable-session response after a retained cookie loses its live authority.</summary>
    internal async Task RequireUnavailableAsync()
    {
        using var result = await client.GetAsync(Home, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(await ContainsAsync(result, Stale), Lost);
    }

    /// <summary>Anonymous account and logout links lead only to sign-in, and the fixed login endpoint rejects a caller-selected return path.</summary>
    internal async Task RequireAnonymousAsync()
    {
        foreach (var path in new[] { Home, Logout })
        {
            using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal(Login, response.Headers.Location?.OriginalString);
        }
        using var queried = await client.GetAsync(Login + Query, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, queried.StatusCode);
    }

    /// <summary>A password submission missing the native antiforgery field cannot publish a session cookie.</summary>
    internal async Task RequireSignInProofAsync(string username, string password)
    {
        var form = await FormAsync(Login);
        form.Remove(Proof);
        form[Username] = username;
        form[Password] = password;
        using var response = await PostAsync(Login, form);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(cookies.GetCookies(origin)[CookieName] is null);
    }

    /// <summary>Proves a real signed-in owner still reaches the administrator password form without a BFF ticket or protocol exchange.</summary>
    internal async Task RequireSeparateAdministratorAsync(BrowserHttpsFixture fixture)
    {
        const string status = "/bff/session", authenticated = "authenticated", start = "/bff/login";
        var token = TestContext.Current.CancellationToken;
        using var bff = ApplicationHttpFixture.Client(fixture.Profile.ClientUri, cookies);
        using var state = await bff.GetAsync(status, token);
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
        using var json = JsonDocument.Parse(await state.Content.ReadAsStringAsync(token));
        Assert.False(json.RootElement.GetProperty(authenticated).GetBoolean());
        using var login = await bff.GetAsync(start, token);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var proof = AdministratorJourney.Input(await login.Content.ReadAsStringAsync(token), AdministratorJourney.Antiforgery);
        using var request = await BrowserIssuerHttp.PostAsync(bff, start, new Dictionary<string, string> { [AdministratorJourney.Antiforgery] = proof });
        Assert.Equal(HttpStatusCode.SeeOther, request.StatusCode);
        var entry = request.Headers.Location;
        Assert.True(entry is { IsAbsoluteUri: true } && entry.GetLeftPart(UriPartial.Authority) == origin.GetLeftPart(UriPartial.Authority));
        var intent = Assert.Single(QueryHelpers.ParseQuery(entry.Query)[BrowserIssuerHttp.Intent]);
        _ = await BrowserIssuerHttp.EntryAsync(client, intent!);
        Assert.Equal(0, fixture.ParRequests);
        Assert.Equal(0, fixture.TokenRequests);
    }

    /// <summary>An authenticated ordinary browser still requires a fresh recovery password and receives no issuer administrator authority.</summary>
    internal async Task RequireIsolatedAccountAsync(string username, string password)
    {
        const string recovery = "/account/recovery/account", ownerName = "username", ownerPassword = "password";
        const string verified = "You signed in to your recovery settings.";
        const string administrator = "/account/administrator/roles/permissions/confirm?Intent=0123456789abcdef0123456789abcdef";
        using var restricted = await client.GetAsync(administrator, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, restricted.StatusCode);
        var fields = await FormAsync(recovery);
        fields[ownerName] = username;
        using var unverified = await PostAsync(recovery, fields);
        Assert.Equal(HttpStatusCode.OK, unverified.StatusCode);
        Assert.True(await ContainsAsync(unverified, Denied));
        Assert.False(await ContainsAsync(unverified, verified));
        fields[ownerPassword] = password;
        using var accepted = await PostAsync(recovery, fields);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.True(await ContainsAsync(accepted, verified));
    }

    /// <summary>Obtains the production antiforgery form, then submits a native password without following redirects.</summary>
    internal async Task SignInAsync(string username, string password, bool accepted = true)
    {
        var fields = await FormAsync(Login);
        fields.Add(Username, username);
        fields.Add(Password, password);
        using var result = await PostAsync(Login, fields);
        if (accepted)
        {
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
            Assert.Equal(Home, result.Headers.Location?.OriginalString);
            var issued = cookies.GetCookies(origin)[CookieName];
            Assert.NotNull(issued);
            Assert.True(issued.Secure && issued.HttpOnly && issued.Path == Root);
            Assert.Equal(DateTime.MinValue, issued.Expires);
            var options = result.Headers.GetValues(SetCookie).Where(header => header.StartsWith(CookieName, StringComparison.Ordinal))
                .Select(header => header.Contains(SameSite, StringComparison.OrdinalIgnoreCase)).ToArray();
            Assert.True(Assert.Single(options));
        }
        else
        {
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            Assert.True(await ContainsAsync(result, Denied), MissingFailure);
        }
    }

    /// <summary>Reads the issuer's setup form without including secrets in diagnostics.</summary>
    internal async Task<string> SetupAsync(string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Obtains hidden fields from the actual GET, including the session-bound sign-out confirmation.</summary>
    internal async Task<Dictionary<string, string>> FormAsync(string path)
    {
        using var result = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var html = await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var fields = new Dictionary<string, string> { [Proof] = IssuerEnvironment.InputValue(html, Proof) };
        if (path == Logout)
        {
            fields.Add(Confirmation, IssuerEnvironment.InputValue(html, Confirmation));
        }
        return fields;
    }

    /// <summary>Includes the exact public HTTPS issuer origin and native cookie jar on every form submission.</summary>
    internal async Task<HttpResponseMessage> PostAsync(string path, Dictionary<string, string> fields)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields) };
        request.Headers.Add(Origin, origin.GetLeftPart(UriPartial.Authority));
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Copies a password-only challenge to exercise simultaneous requests against independent issuers.</summary>
    internal OrdinarySessionBrowser CopyChallenge(Uri endpoint) => CopyCookies(endpoint, AuthenticatorEvidence.Challenge);

    /// <summary>Copies only explicitly named private browser state for a concurrent request to a second replica.</summary>
    internal OrdinarySessionBrowser CopyCookies(Uri endpoint, params string[] names)
    {
        var snapshot = new CookieContainer();
        foreach (var name in names)
        {
            var issued = cookies.GetCookies(origin)[name];
            Assert.True(issued is { Secure: true, HttpOnly: true, Path: Root });
            snapshot.Add(origin, new Cookie(name, issued.Value, Root) { Secure = true, HttpOnly = true });
        }
        return new(endpoint, origin, snapshot);
    }

    /// <summary>Requires an unauthorised settings request to return only to its fixed destination.</summary>
    internal async Task RequireRedirectAsync(string path, string expected)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
    }

    /// <summary>Captures only this browser's ordinary handle into an independent jar for a later replica read.</summary>
    internal OrdinarySessionBrowser Snapshot(Uri endpoint)
    {
        var issued = cookies.GetCookies(origin)[CookieName];
        Assert.NotNull(issued);
        var snapshot = new CookieContainer();
        snapshot.Add(origin, new Cookie(CookieName, issued.Value, Root) { Secure = true, HttpOnly = true });
        return new(endpoint, origin, snapshot);
    }

    /// <summary>Checks a fixed safe marker while leaving cookies, proofs and protected markup out of test errors.</summary>
    internal static async Task<bool> ContainsAsync(HttpResponseMessage result, string marker) =>
        WebUtility.HtmlDecode(await result.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).Contains(marker, StringComparison.Ordinal);

    /// <summary>Releases the underlying TLS client and its owned handler.</summary>
    public void Dispose() => client.Dispose();
}
