using System.Net;
using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Registers a public installed app and reads back its identity and claimed HTTPS callback from the version-bound editor.</summary>
internal static class ApplicationNativeEditor
{
    private const string Applications = "/applications";
    private const string Register = "/bff/api/v1/applications/native-registrations";
    private const string Create = "Create application";
    private const string Native = "native";
    private const string Profile = "#editor-profile";
    private const string ClientField = "#editor-clientId";
    private const string DisplayField = "#editor-displayName";
    private const string CallbackField = "#editor-redirectUris";
    private const string Inapplicable = "#editor-credentialExpiresAt,#editor-kid,#editor-modulus,#editor-exponent,#editor-origins";
    private const string Secret = "#created-client-secret";
    private const string Label = "Managed public native application";
    private const string Client = "editor-installed-app";
    private const string Display = "Installed application";
    private const string Callback = "https://mobile.example.test/callback";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string RedirectUris = "redirect_uris";

    /// <summary>Checks the exact native integration profile and returns the saved client and single callback to the native app.</summary>
    internal static async Task<ApplicationEditorRegistration> RegisterAsync(IPage page, Uri origin)
    {
        var version = await CreateAsync(page, origin);
        var (id, settings) = await ApplicationEditorBinding.ReadIntegrationAsync(page, origin, Client, version);
        await Assertions.Expect(page.GetByText(Label, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        using var example = JsonDocument.Parse(settings);
        var expected = new
        {
            client_id = Client,
            redirect_uris = new[] { Callback },
            response_types = new[] { OpenIddictConstants.ResponseTypes.Code },
            token_endpoint_auth_method = OpenIddictConstants.ClientAuthenticationMethods.None,
            code_challenge_method = OpenIddictConstants.CodeChallengeMethods.Sha256,
            scope = OpenIddictConstants.Scopes.OpenId
        };
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), example.RootElement));
        return new(id, example.RootElement.GetProperty(OpenIddictConstants.Parameters.ClientId).GetString()!,
            Assert.Single(example.RootElement.GetProperty(RedirectUris).EnumerateArray()).GetString()!);
    }

    /// <summary>Requires a CSRF-protected native POST containing just the identity and callback, followed by the rendered public profile.</summary>
    private static async Task<string> CreateAsync(IPage page, Uri origin)
    {
        await page.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        var create = page.GetByRole(AriaRole.Button, new()
        {
            Name = Create,
            Exact = true
        });
        await create.ClickAsync();
        await page.Locator(Profile).SelectOptionAsync(Native);
        Assert.Equal(0, await page.Locator(Inapplicable).CountAsync());
        await page.Locator(ClientField).FillAsync(Client);
        await page.Locator(DisplayField).FillAsync(Display);
        await page.Locator(CallbackField).FillAsync(Callback);
        var endpoint = new Uri(origin, Register).AbsoluteUri;
        var result = await page.RunAndWaitForResponseAsync(() => create.ClickAsync(),
            response => response.Request.Method == HttpMethod.Post.Method && response.Url == endpoint);
        Assert.Equal((int)HttpStatusCode.Created, result.Status);
        Assert.False(string.IsNullOrEmpty(await result.Request.HeaderValueAsync(Csrf)));
        var expected = JsonSerializer.SerializeToElement(new ApplicationNativeCreate(Client, Display, [Callback]), JsonSerializerOptions.Web);
        using var sent = JsonDocument.Parse(result.Request.PostDataBuffer!);
        Assert.True(JsonElement.DeepEquals(expected, sent.RootElement));
        await Assertions.Expect(page.GetByText(Label, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        Assert.Equal(0, await page.Locator(Secret).CountAsync());
        return await ApplicationEditorBinding.HeadersAsync(result);
    }
}
