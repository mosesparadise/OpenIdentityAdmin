using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Sessions;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Drives genuine password/MFA, native network code exchange and API bearer validation over real HTTPS; it does not emulate a browser engine.</summary>
internal sealed class ApplicationHttpFixture(BrowserHttpsFixture environment, HttpClient browser, HttpClient issuer, HttpClient api) : IAsyncDisposable
{
    internal const string Collection = "/bff/api/v1/applications";
    internal const string ApiCollection = "/api/v1/applications";
    private const string MachineSuffix = "/machine-registrations";
    private const string BrowserSuffix = "/browser-registrations";

    private const string NativeSuffix = "/native-registrations";
    private const string EnableSuffix = "/enable";
    private const string DisableSuffix = "/disable";
    private const string TokenPath = Collection + "/antiforgery";
    private const string LoginPath = "/bff/login";
    private const string FactorCode = "Code";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string Origin = "Origin";
    private const string Media = "application/json";
    private const string TokenField = "requestToken";
    private const string Bearer = "Bearer";
    internal BrowserHttpsFixture Environment => environment;
    internal HttpClient Browser => browser;
    internal HttpClient Api => api;
    internal HttpClient IssuerClient => issuer;
    internal DateTimeOffset Now => environment.Issuer.Account.Journey.Clock.Now;
    internal DateTimeOffset AccessExpiresAt
    {
        get; private set;
    }
    internal string SourceSession { get; private set; } = string.Empty;
    internal string Access { private get; set; } = string.Empty;

    /// <summary>Provides the server-signed deadline independently of the browser ticket's retained expires-in estimate.</summary>
    internal DateTimeOffset SignedAccessExpiry => new JsonWebToken(Access).ValidTo;

    /// <summary>Identifies the exact persisted token entry corresponding to the original signed credential.</summary>
    internal string AccessEntryId => new JsonWebToken(Access).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;

    /// <summary>Uses the genuine fixed-administrator credential only against the supplied issuer route for wrong-profile protocol controls.</summary>
    internal async Task<HttpResponseMessage> FixedIssuerBearerAsync(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, Access);
        return await issuer.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Owns actual three-host TLS composition and runs the real ceremony before obtaining any protected API credential.</summary>
    internal static async Task<ApplicationHttpFixture> CreateAsync(BootstrapFixture fixture, string provider, ApplicationWriteFault? fault = null, bool managed = false,
        Action<IServiceCollection>? configureIssuer = null, bool workspace = false, Action<IServiceCollection>? configureApi = null, FactorClock? clock = null, bool protectedDocuments = false, BrowserPilotClient? pilot = null, bool recovery = false, string? resetKey = null,
        Action<IServiceCollection>? configureClient = null, bool inventory = false, CookieContainer? sharedCookies = null, bool distinctSites = false)
    {
        var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, distinctSites: distinctSites, inventory: inventory, configureClient: configureClient, pilot: pilot, workspace: workspace, applications: true, managed: managed, protectedDocuments: protectedDocuments, recovery: recovery, resetKey: resetKey, clock: clock, configureIssuer: configureIssuer, configureApi: services =>
        {
            if (fault is not null)
            {
                services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault));
            }
            configureApi?.Invoke(services);
        });
        var cookies = sharedCookies ?? new CookieContainer();
        var browser = Client(environment.Profile.ClientUri, cookies);
        var issuer = Client(environment.Profile.Issuer, cookies);
        var api = Client(environment.Api!.Address, new CookieContainer());
        var result = new ApplicationHttpFixture(environment, browser, issuer, api);
        try
        {
            await result.SignInAsync();
            return result;
        }
        catch { await result.DisposeAsync(); throw; }
    }

    /// <summary>Uses platform TLS trust and explicit redirects without authentication replacements, retries or private-key sharing with the API.</summary>
    internal static HttpClient Client(Uri address, CookieContainer cookies) => new(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = cookies }) { BaseAddress = address };

    /// <summary>Follows only the actual known BFF/issuer redirect chain while submitting genuine native form proofs and unused MFA.</summary>
    private async Task SignInAsync()
    {
        var journey = environment.Issuer.Account.Journey;
        await SignInBrowserAsync(environment, browser, issuer, journey.Lease.Username, journey.Lease.Password,
            () => IssuerContinuationProviderFixture.UnusedCodeAsync(journey));
        await using var scope = environment.Client.Services.CreateAsyncScope();
        var row = await scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>().Set<AdminSessionTicket>().AsNoTracking()
            .SingleAsync(value => value.RevokedAt == null, TestContext.Current.CancellationToken);
        var ticket = scope.ServiceProvider.GetRequiredService<SessionTicketCodec>().Unprotect(row)!;
        SourceSession = ticket.Principal.FindFirst(BrowserSessionClaims.Session)!.Value;
        var access = BrowserAccessCredential.Read(ticket.Properties, Now)!;
        Access = access.Value;
        AccessExpiresAt = access.ExpiresAt;
    }

    /// <summary>Authenticates an individual account through the real fixed-client password, factor and callback using its own cookie jar.</summary>
    internal static async Task SignInBrowserAsync(BrowserHttpsFixture environment, HttpClient browser, HttpClient issuer, string username, string credential, Func<Task<string>> unusedCode)
    {
        using var page = await browser.GetAsync(LoginPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var csrf = AdministratorJourney.Input(await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), AdministratorJourney.Antiforgery);
        using var start = await BrowserIssuerHttp.PostAsync(browser, LoginPath, new Dictionary<string, string> { [AdministratorJourney.Antiforgery] = csrf });
        Assert.Equal(HttpStatusCode.SeeOther, start.StatusCode);
        var entry = await BrowserIssuerHttp.EntryAsync(issuer, QueryHelpers.ParseQuery(start.Headers.Location!.Query)[BrowserIssuerHttp.Intent].Single()!);
        entry[BrowserIssuerHttp.Username] = username;
        entry[BrowserIssuerHttp.Password] = credential;
        using var password = await BrowserIssuerHttp.PostAsync(issuer, BrowserIssuerHttp.Login, entry);
        var factor = await BrowserIssuerHttp.FactorAsync(issuer, password, environment.Profile.ClientUri);
        factor[FactorCode] = await unusedCode();
        using var complete = await BrowserIssuerHttp.PostAsync(issuer, BrowserIssuerHttp.Mfa, factor);
        Assert.Equal(HttpStatusCode.Redirect, complete.StatusCode);
        using var resume = await browser.GetAsync(complete.Headers.Location, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, resume.StatusCode);
        using var authorize = await issuer.GetAsync(resume.Headers.Location, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        using var callback = await browser.GetAsync(authorize.Headers.Location, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.SeeOther, callback.StatusCode);
    }

    /// <summary>Acquires the actual native application-family proof through the authenticated BFF route.</summary>
    internal async Task<string> TokenAsync()
    {
        using var response = await browser.GetAsync(TokenPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty(TokenField).GetString()!;
    }

    /// <summary>Sends one explicit JSON mutation with genuine CSRF or actual server bearer; generated secrets never become request input.</summary>
    internal async Task<HttpResponseMessage> CreateAsync(string body, bool direct = false, bool authenticated = true, bool native = false, bool browserProfile = false, bool machine = false)
    {
        var path = (direct ? ApiCollection : Collection) + (machine ? MachineSuffix : browserProfile ? BrowserSuffix : native ? NativeSuffix : string.Empty);
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, Media) };
        if (direct)
        {
            if (authenticated)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, Access);
            }
        }
        else
        {
            request.Headers.Add(Origin, environment.Profile.ClientUri.GetLeftPart(UriPartial.Authority));
            request.Headers.Add(Csrf, await TokenAsync());
        }
        return await (direct ? api : browser).SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends the finite mapped edit or replacement with actual bearer or native browser proof; explicit overrides exercise admission failures.</summary>
    internal async Task<HttpResponseMessage> UpdateAsync(string id, string body, string? version, bool replacement = false,
        bool direct = false, bool authenticated = true, string? origin = null, string? csrf = null, bool? enabled = null)
    {
        const string separator = "/";
        const string suffix = "/secret-replacements";
        using var request = new HttpRequestMessage(replacement || enabled is not null ? HttpMethod.Post : HttpMethod.Put,
            (direct ? ApiCollection : Collection) + separator + Uri.EscapeDataString(id) + (enabled is { } state ? state ? EnableSuffix : DisableSuffix : replacement ? suffix : string.Empty))
        {
            Content = new StringContent(body, Encoding.UTF8, Media)
        };
        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation(Microsoft.Net.Http.Headers.HeaderNames.IfMatch, version);
        }
        if (direct && authenticated)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, Access);
        }
        else if (!direct)
        {
            request.Headers.Add(Origin, origin ?? environment.Profile.ClientUri.GetLeftPart(UriPartial.Authority));
            if (authenticated)
            {
                request.Headers.Add(Csrf, csrf ?? await TokenAsync());
            }
        }
        return await (direct ? api : browser).SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends one closed management test request with genuine bearer or browser proof and optional explicit idempotency binding.</summary>
    internal async Task<HttpResponseMessage> CatalogueAsync(HttpMethod method, string path, string? body = null, string? version = null,
        bool direct = true, bool authenticated = true, string? csrf = null, string? key = null)
    {
        const string requestKey = "Idempotency-Key";
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, Media);
        }
        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation(Microsoft.Net.Http.Headers.HeaderNames.IfMatch, version);
        }
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation(requestKey, key);
        }
        if (direct && authenticated)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, Access);
        }
        else if (!direct)
        {
            request.Headers.Add(Origin, environment.Profile.ClientUri.GetLeftPart(UriPartial.Authority));
            if (csrf is not null)
            {
                request.Headers.Add(Csrf, csrf);
            }
        }
        return await (direct ? api : browser).SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a direct genuine bearer details read without copying that credential into the BFF request surface.</summary>
    internal async Task<HttpResponseMessage> DirectGetAsync(string path, bool authenticated = true, string? credential = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (authenticated)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, credential ?? Access);
        }
        return await api.SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Sends a single explicit grant operation through genuine HTTPS bearer or browser proof, allowing finite negative input overrides.</summary>
    internal async Task<HttpResponseMessage> GrantAsync(string id, string body, string? version, string? key, bool direct = false,
        string? jobId = null, bool authenticated = true, string? csrf = null, string? origin = null)
    {
        const string separator = "/";
        const string suffix = "/grant-revocations";
        const string continuation = "/continue";
        const string requestKey = "Idempotency-Key";
        var path = (direct ? ApiCollection : Collection) + separator + Uri.EscapeDataString(id) + suffix +
            (jobId is null ? string.Empty : separator + jobId + continuation);
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, Media) };
        if (version is not null)
        {
            request.Headers.TryAddWithoutValidation(Microsoft.Net.Http.Headers.HeaderNames.IfMatch, version);
        }
        if (key is not null)
        {
            request.Headers.TryAddWithoutValidation(requestKey, key);
        }
        if (direct && authenticated)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, Access);
        }
        else if (!direct)
        {
            request.Headers.Add(Origin, origin ?? environment.Profile.ClientUri.GetLeftPart(UriPartial.Authority));
            if (authenticated)
            {
                request.Headers.Add(Csrf, csrf ?? await TokenAsync());
            }
        }
        return await (direct ? api : browser).SendAsync(request, TestContext.Current.CancellationToken);
    }

    /// <summary>Observes persisted state through a separate ordinary test scope; production endpoints retain their own owned/read-only children.</summary>
    internal AsyncServiceScope Scope()
    {
        var scope = environment.Api!.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.LegacyPilot);
        return scope;
    }

    /// <summary>Disposes test clients before real hosts and provider leases.</summary>
    public async ValueTask DisposeAsync()
    {
        api.Dispose();
        issuer.Dispose();
        browser.Dispose();
        await environment.DisposeAsync();
    }
}
