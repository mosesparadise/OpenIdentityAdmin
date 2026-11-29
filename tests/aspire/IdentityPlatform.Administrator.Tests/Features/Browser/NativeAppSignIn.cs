using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Acts as an installed public client, retaining its PKCE verifier while the human signs in through the actual issuer pages.</summary>
internal static class NativeAppSignIn
{
    private const string Authorize = "/connect/authorize";
    private const string Token = "/connect/token";
    private const string Approve = "Allow sign-in";
    private const string Bearer = "Bearer";
    private const int DispatchSeconds = 20;

    /// <summary>Starts one correlated browser request and uses the original verifier only after the issuer delivers the approved app link.</summary>
    internal static async Task<ManagedBrowserFlow> RunAsync(BrowserHttpsFixture environment, IPage page,
        HttpClient client, ApplicationEditorRegistration registration)
    {
        var account = environment.Issuer.Account;
        var issuer = environment.Profile.Issuer;
        var flow = new ManagedBrowserFlow(registration, account.ActorId);
        flow.Initialize();
        var location = QueryHelpers.AddQueryString(new Uri(issuer, Authorize).AbsoluteUri, flow.Initial!);
        await page.GotoAsync(location);
        await ManagedBrowserJourney.CredentialsAsync(page, issuer, account.Journey.Lease.Username, account.Journey.Lease.Password,
            () => IssuerContinuationProviderFixture.UnusedCodeAsync(account.Journey));
        var dispatch = environment.ArmAppLink();
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Approve,
            Exact = true
        }).ClickAsync();
        var callback = await dispatch.Delivery.WaitAsync(TimeSpan.FromSeconds(DispatchSeconds), TestContext.Current.CancellationToken);
        var code = ReadCode(callback, flow, issuer);
        await ExchangeAsync(client, issuer, flow, code);
        await BrowserSecretOracle.StorageAsync(page, [flow.Verifier, .. flow.Secrets]);
        return flow;
    }

    /// <summary>Requires the exact saved HTTPS destination and single code, state and issuer fields from the actual OpenIddict redirect.</summary>
    private static string ReadCode(string location, ManagedBrowserFlow flow, Uri issuer)
    {
        var queryStart = location.IndexOf('?');
        Assert.True(queryStart > 0 && location.AsSpan(0, queryStart).SequenceEqual(flow.Registration.Callback));
        Assert.True(Uri.TryCreate(location, UriKind.Absolute, out var callback) && callback.Fragment.Length == 0);
        var fields = QueryHelpers.ParseQuery(callback.Query);
        Assert.True(fields.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(
            [OpenIddictConstants.Parameters.Code, OpenIddictConstants.Parameters.State, OpenIddictConstants.Parameters.Iss]));
        Assert.True(fields.All(field => field.Value.Count == 1));
        Assert.True(fields[OpenIddictConstants.Parameters.State] == flow.State && fields[OpenIddictConstants.Parameters.Iss] == issuer.AbsoluteUri);
        var code = fields[OpenIddictConstants.Parameters.Code].ToString();
        Assert.False(string.IsNullOrEmpty(code));
        return code;
    }

    /// <summary>Redeems over a cookie-free HTTPS channel with the public client ID and S256 verifier, then validates tokens and UserInfo.</summary>
    private static async Task ExchangeAsync(HttpClient client, Uri issuer, ManagedBrowserFlow flow, string code)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [OpenIddictConstants.Parameters.GrantType] = OpenIddictConstants.GrantTypes.AuthorizationCode,
            [OpenIddictConstants.Parameters.ClientId] = flow.Registration.ClientId,
            [OpenIddictConstants.Parameters.RedirectUri] = flow.Registration.Callback,
            [OpenIddictConstants.Parameters.Code] = code,
            [OpenIddictConstants.Parameters.CodeVerifier] = flow.Verifier
        });
        var token = TestContext.Current.CancellationToken;
        using var exchange = await client.PostAsync(new Uri(issuer, Token), form, token);
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        Assert.True(exchange.Headers.CacheControl?.NoStore == true);
        using var body = JsonDocument.Parse(await exchange.Content.ReadAsByteArrayAsync(token));
        ManagedBrowserRelyingParty.RequireResponse(body.RootElement, projection: null);
        await ManagedIdentityTokenOracle.ValidateAsync(client, issuer, flow.Registration.ClientId, flow.Nonce, flow.Subject, body.RootElement);
        using var read = new HttpRequestMessage(HttpMethod.Get, new Uri(issuer, ManagedConsentTest.UserInfo));
        read.Headers.Authorization = new AuthenticationHeaderValue(Bearer, body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString());
        using var info = await client.SendAsync(read, token);
        await ManagedConsentTest.RequireAsync(info, flow.Subject, email: null, verified: false);
        flow.Complete(body.RootElement);
    }
}
