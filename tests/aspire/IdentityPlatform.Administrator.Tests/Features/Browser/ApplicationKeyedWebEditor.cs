using System.Globalization;
using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Registers a web relying party through React and reopens the exact client, callback and public signing key.</summary>
internal static class ApplicationKeyedWebEditor
{
    private const string Applications = "/applications";
    private const string Endpoint = "/bff/api/v1/applications/web-key-registrations";
    private const string Create = "Create application";
    private const string Profile = "keyed-web";
    private const string Client = "browser-keyed-web";
    private const string Display = "Signed web application";
    private const string RedirectUris = "redirect_uris";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string ProfileField = "#editor-profile";
    private const string ClientField = "#editor-clientId";
    private const string DisplayField = "#editor-displayName";
    private const string CallbackField = "#editor-redirectUris";
    private const string ExpiryField = "#editor-credentialExpiresAt";
    private const string ReplaceKey = "Replace public key";
    private const string ConfirmationLink = "Confirm public key replacement";
    private const string SecretOutput = "#created-client-secret";
    private const int LifetimeMinutes = 30;

    /// <summary>Resolves the actual stored client ID and callback from the version-bound integration example before sign-in.</summary>
    internal static async Task<ApplicationEditorRegistration> RegisterAsync(IPage page, BrowserHttpsFixture environment, string callback, ApplicationPublicKey publicKey)
    {
        var origin = environment.Profile.ClientUri;
        var expiry = environment.Issuer.Account.Journey.Clock.Now.AddMinutes(LifetimeMinutes)
            .ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var input = new ApplicationKeyWebCreate(new(Client, Display, [callback], expiry), publicKey);
        var version = await CreateAsync(page, origin, input);
        var (id, settings) = await ApplicationEditorBinding.ReadIntegrationAsync(page, origin, Client, version);
        await RequireReplacementReviewAsync(page);
        using var example = JsonDocument.Parse(settings);
        var expected = new
        {
            client_id = Client,
            redirect_uris = new[] { callback },
            response_types = new[] { OpenIddictConstants.ResponseTypes.Code },
            token_endpoint_auth_method = OpenIddictConstants.ClientAuthenticationMethods.PrivateKeyJwt,
            code_challenge_method = OpenIddictConstants.CodeChallengeMethods.Sha256,
            scope = OpenIddictConstants.Scopes.OpenId,
            token_endpoint_auth_signing_alg = SecurityAlgorithms.RsaSha256
        };
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), example.RootElement));
        return new(id, example.RootElement.GetProperty(OpenIddictConstants.Parameters.ClientId).GetString()!,
            Assert.Single(example.RootElement.GetProperty(RedirectUris).EnumerateArray()).GetString()!);
    }

    /// <summary>Invalid key replacement stays local and cancellation returns to the same action before signed exchange.</summary>
    private static async Task RequireReplacementReviewAsync(IPage page)
    {
        var replace = EditorRecoveryView.Button(page, ReplaceKey);
        await replace.PressAsync(EditorRecoveryView.Enter);
        await EditorRecoveryView.HeadingAsync(page, ReplaceKey);
        var confirmed = page.Locator(EditorRecoveryView.Confirmation);
        Assert.False(await confirmed.IsCheckedAsync());
        await replace.PressAsync(EditorRecoveryView.Enter);
        var summary = page.GetByRole(AriaRole.Alert);
        await Assertions.Expect(summary).ToBeFocusedAsync();
        await summary.GetByRole(AriaRole.Link, new()
        {
            Name = ConfirmationLink
        }).PressAsync(EditorRecoveryView.Enter);
        await Assertions.Expect(confirmed).ToBeFocusedAsync();
        await confirmed.CheckAsync();
        await Assertions.Expect(summary.GetByText(ConfirmationLink)).ToHaveCountAsync(0);
        Assert.Equal(0, await page.Locator(SecretOutput).CountAsync());
        await EditorRecoveryView.Button(page, EditorRecoveryView.Cancel).PressAsync(EditorRecoveryView.Enter);
        await Assertions.Expect(replace).ToBeFocusedAsync();
        await replace.PressAsync(EditorRecoveryView.Enter);
        Assert.False(await confirmed.IsCheckedAsync());
        await EditorRecoveryView.Button(page, EditorRecoveryView.Cancel).PressAsync(EditorRecoveryView.Enter);
        await Assertions.Expect(replace).ToBeFocusedAsync();
    }

    /// <summary>Observes the real CSRF-protected create request and waits for the server-confirmed key metadata in the editor.</summary>
    private static async Task<string> CreateAsync(IPage page, Uri origin, ApplicationKeyWebCreate input)
    {
        await page.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        var create = page.GetByRole(AriaRole.Button, new()
        {
            Name = Create,
            Exact = true
        });
        await create.ClickAsync();
        await page.Locator(ProfileField).SelectOptionAsync(Profile);
        await page.Locator(ClientField).FillAsync(Client);
        await page.Locator(DisplayField).FillAsync(Display);
        await page.Locator(CallbackField).FillAsync(Assert.Single(input.Application.RedirectUris));
        await page.Locator(ExpiryField).FillAsync(input.Application.CredentialExpiresAt);
        await ApplicationEditorPublicKey.FillAsync(page, input.PublicKey);
        var endpoint = new Uri(origin, Endpoint).AbsoluteUri;
        var created = await page.RunAndWaitForResponseAsync(() => create.ClickAsync(),
            response => response.Request.Method == HttpMethod.Post.Method && response.Url == endpoint);
        Assert.Equal((int)HttpStatusCode.Created, created.Status);
        Assert.False(string.IsNullOrEmpty(await created.Request.HeaderValueAsync(Csrf)));
        await ApplicationEditorPublicKey.RequireCreatedAsync(page, created.Request, input);
        Assert.Equal(0, await page.Locator(SecretOutput).CountAsync());
        return await ApplicationEditorBinding.HeadersAsync(created);
    }
}
