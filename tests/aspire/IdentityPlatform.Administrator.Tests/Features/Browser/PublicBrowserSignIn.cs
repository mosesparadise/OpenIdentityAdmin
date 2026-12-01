using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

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
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Allow,
            Exact = true
        }).ClickAsync();
        await page.WaitForURLAsync(url => Uri.TryCreate(url, UriKind.Absolute, out var actual) && actual.GetLeftPart(UriPartial.Path) == registration.Callback);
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
}
