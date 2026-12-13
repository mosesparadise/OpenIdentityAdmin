using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;
using OpenIddict.Abstractions;
using Location = IdentityPlatform.Administrator.Tests.Features.Browser.ManagedBrowserDiagnostic.Location;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>A separate public browser client on trusted HTTPS. Its host serves static pages and never performs a token exchange.</summary>
internal static class PublicBrowserSignIn
{
    private const string Start = "/start";
    internal const string Callback = "/callback";
    private const string Html = "text/html";
    private const string Document = "<!doctype html><html lang='en'><head><meta charset='utf-8'><title>Browser client</title></head><body><main>Browser client</main></body></html>";
    private const string NoStore = "no-store";
    private const string NoReferrer = "no-referrer";
    private const string ReferrerPolicy = "Referrer-Policy";
    private const string ContentPolicy = "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; connect-src ";
    private const string Allow = "Allow sign-in";
    private const string Url = "url";
    private const string Tokens = "tokens";
    private const string Subject = "subject";
    private const string Nonce = "nonce";

    /// <summary>Serves the public client's two document paths on an IP origin distinct from the localhost issuer.</summary>
    internal static async Task<Uri> StartAsync(WebApplication host, Uri issuer)
    {
        host.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = NoStore;
            context.Response.Headers[ReferrerPolicy] = NoReferrer;
            context.Response.Headers.ContentSecurityPolicy = ContentPolicy + issuer.GetLeftPart(UriPartial.Authority);
            await next();
        });
        host.MapGet(Start, () => Results.Content(Document, Html));
        host.MapGet(Callback, () => Results.Content(Document, Html));
        return await BrowserClientHost.StartAsync(host, IPAddress.Loopback.ToString());
    }

    /// <summary>Uses the saved configuration to complete browser consent, redeem with PKCE and make a bearer UserInfo fetch.</summary>
    internal static async Task<(string Nonce, JsonElement Tokens)> RunAsync(BrowserHttpsFixture environment, IPage page,
        Uri origin, HttpClient verifier, ApplicationEditorRegistration registration)
    {
        var issuer = environment.Profile.Issuer;
        Assert.NotEqual(origin.Authority, issuer.Authority);
        await page.GotoAsync(new Uri(origin, Start).AbsoluteUri);
        var intent = await page.EvaluateAsync<JsonElement>(PublicBrowserProtocol.Begin,
            new
            {
                issuer = issuer.AbsoluteUri,
                client = registration.ClientId,
                callback = registration.Callback
            });
        var nonce = intent.GetProperty(Nonce).GetString()!;
        await page.GotoAsync(intent.GetProperty(Url).GetString()!);
        var account = environment.Issuer.Account;
        await ManagedBrowserJourney.CredentialsAsync(page, issuer, account.Journey.Lease.Username, account.Journey.Lease.Password,
            () => IssuerContinuationProviderFixture.UnusedCodeAsync(account.Journey));
        await new ConsentNavigation(issuer, origin, registration.Callback).ApproveAsync(page);
        using var result = JsonDocument.Parse(await page.EvaluateAsync<string>(PublicBrowserProtocol.Redeem));
        var tokens = result.RootElement.GetProperty(Tokens).Clone();
        Assert.True(page.Url == registration.Callback);
        ManagedBrowserRelyingParty.RequireResponse(tokens, projection: null);
        await ManagedIdentityTokenOracle.ValidateAsync(verifier, issuer, registration.ClientId, nonce, account.ActorId, tokens);
        var access = tokens.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!;
        Assert.Equal(account.ActorId, result.RootElement.GetProperty(Subject).GetString());
        await BrowserSecretOracle.StorageAsync(page, [access, tokens.GetProperty(OpenIddictConstants.Parameters.IdToken).GetString()!]);
        return (nonce, tokens);
    }

    /// <summary>Observes the main document before the only consent submission, without retaining query values or response bodies.</summary>
    private sealed class ConsentNavigation(Uri issuer, Uri origin, string callback)
    {
        private static readonly CompositeFormat Summary = CompositeFormat.Parse(
            "public-client consent={0} authorize={1} callback={2} failed={3} location={4}");
        private readonly int[] statuses = new int[Enum.GetValues<Location>().Length];
        private Location? failed;

        /// <summary>Requires the original exact callback URL and successful document response before running the in-page exchange.</summary>
        internal async Task ApproveAsync(IPage page)
        {
            var approve = page.GetByRole(AriaRole.Button, new()
            {
                Name = Allow,
                Exact = true
            });
            page.Response += Response;
            page.RequestFailed += Failed;
            try
            {
                var arrived = page.WaitForURLAsync(url => Uri.TryCreate(url, UriKind.Absolute, out var actual) &&
                    actual.GetLeftPart(UriPartial.Path) == callback);
                await Task.WhenAll(arrived, approve.ClickAsync());
                Assert.Equal((int)HttpStatusCode.OK, statuses[(int)Location.RpCallback]);
            }
            catch
            {
                ApplicationEditorResponse.Report(() => string.Format(CultureInfo.InvariantCulture, Summary,
                    statuses[(int)Location.IssuerAccount], statuses[(int)Location.IssuerAuthorize], statuses[(int)Location.RpCallback],
                    failed, ManagedBrowserDiagnostic.Locate(page.IsClosed ? null : page.Url, issuer, origin)),
                    value => TestContext.Current.TestOutputHelper?.WriteLine(value));
                throw;
            }
            finally
            {
                page.Response -= Response;
                page.RequestFailed -= Failed;
            }
        }

        /// <summary>Projects top-level document traffic to closed route labels and HTTP status only.</summary>
        private void Response(object? sender, IResponse response)
        {
            if (response.Request.IsNavigationRequest && response.Frame.ParentFrame is null)
            {
                statuses[(int)ManagedBrowserDiagnostic.Locate(response.Url, issuer, origin)] = response.Status;
            }
        }

        /// <summary>Reports a failed document route without recording any browser message or URL.</summary>
        private void Failed(object? sender, IRequest request)
        {
            if (request.IsNavigationRequest)
            {
                failed = ManagedBrowserDiagnostic.Locate(request.Url, issuer, origin);
            }
        }
    }
}
