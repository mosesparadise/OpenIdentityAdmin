using System.Net;
using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Registers a public code client and reads back its identity, callback and profile settings from the version-bound editor.</summary>
internal static class ApplicationPublicCodeEditor
{
    private const string Applications = "/applications";
    private const string BrowserEndpoint = "/bff/api/v1/applications/browser-registrations";
    private const string NativeEndpoint = "/bff/api/v1/applications/native-registrations";
    private const string Create = "Create application";
    private const string Browser = "browser";
    private const string Native = "native";
    private const string Profile = "#editor-profile";
    private const string ClientField = "#editor-clientId";
    private const string DisplayField = "#editor-displayName";
    private const string CallbackField = "#editor-redirectUris";
    private const string OriginField = "#editor-origins";
    private const string Inapplicable = "#editor-credentialExpiresAt,#editor-kid,#editor-modulus,#editor-exponent";
    private const string Secret = "#created-client-secret";
    private const string SavedOrigins = ".application-detail-grid dt";
    private const string OriginsLabel = "Allowed browser origins";
    private const string OriginItems = "xpath=following-sibling::dd//li";
    private const string BrowserLabel = "Managed public browser application";
    private const string NativeLabel = "Managed public native application";
    private const string BrowserClient = "editor-browser-app";
    private const string NativeClient = "editor-installed-app";
    private const string BrowserDisplay = "Browser application";
    private const string NativeDisplay = "Installed application";
    private const string Callback = "https://mobile.example.test/callback";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string RedirectUris = "redirect_uris";

    /// <summary>Checks the saved native callback and public integration settings.</summary>
    internal static Task<ApplicationEditorRegistration> RegisterNativeAsync(IPage page, Uri origin) =>
        RegisterAsync(page, origin, new ApplicationNativeCreate(NativeClient, NativeDisplay, [Callback]), null);

    /// <summary>Supplies an explicit browser origin alongside the callback and checks both in the saved view.</summary>
    internal static Task<ApplicationEditorRegistration> RegisterBrowserAsync(IPage page, Uri origin, string callback, string browserOrigin) =>
        RegisterAsync(page, origin, new ApplicationNativeCreate(BrowserClient, BrowserDisplay, [callback]), browserOrigin);

    /// <summary>Checks the complete integration example after a new details request bound to the creation ETag.</summary>
    private static async Task<ApplicationEditorRegistration> RegisterAsync(IPage page, Uri origin, ApplicationNativeCreate input, string? browserOrigin)
    {
        var version = await CreateAsync(page, origin, input, browserOrigin);
        var (id, settings) = await ApplicationEditorBinding.ReadIntegrationAsync(page, origin, input.ClientId, version);
        await VisibleAsync(page, browserOrigin is null ? NativeLabel : BrowserLabel);
        if (browserOrigin is not null)
        {
            var label = page.Locator(SavedOrigins).And(page.GetByText(OriginsLabel, new()
            {
                Exact = true
            }));
            await Assertions.Expect(label.Locator(OriginItems)).ToHaveTextAsync([browserOrigin]);
        }
        using var example = JsonDocument.Parse(settings);
        var expected = new
        {
            client_id = input.ClientId,
            redirect_uris = input.RedirectUris,
            response_types = new[] { OpenIddictConstants.ResponseTypes.Code },
            token_endpoint_auth_method = OpenIddictConstants.ClientAuthenticationMethods.None,
            code_challenge_method = OpenIddictConstants.CodeChallengeMethods.Sha256,
            scope = OpenIddictConstants.Scopes.OpenId
        };
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), example.RootElement));
        return new(id, example.RootElement.GetProperty(OpenIddictConstants.Parameters.ClientId).GetString()!,
            Assert.Single(example.RootElement.GetProperty(RedirectUris).EnumerateArray()).GetString()!);
    }

    /// <summary>Requires a CSRF-protected profile-specific POST containing exactly the public configuration and waits for the saved profile.</summary>
    private static async Task<string> CreateAsync(IPage page, Uri origin, ApplicationNativeCreate input, string? browserOrigin)
    {
        await page.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        var create = page.GetByRole(AriaRole.Button, new()
        {
            Name = Create,
            Exact = true
        });
        await create.ClickAsync();
        await page.Locator(Profile).SelectOptionAsync(browserOrigin is null ? Native : Browser);
        Assert.Equal(0, await page.Locator(Inapplicable).CountAsync());
        await page.Locator(ClientField).FillAsync(input.ClientId);
        await page.Locator(DisplayField).FillAsync(input.DisplayName);
        await page.Locator(CallbackField).FillAsync(Assert.Single(input.RedirectUris));
        var expected = await SetOriginAsync(page, input, browserOrigin);
        var endpoint = new Uri(origin, browserOrigin is null ? NativeEndpoint : BrowserEndpoint).AbsoluteUri;
        var result = await page.RunAndWaitForResponseAsync(() => create.ClickAsync(),
            response => response.Request.Method == HttpMethod.Post.Method && response.Url == endpoint);
        Assert.Equal((int)HttpStatusCode.Created, result.Status);
        Assert.False(string.IsNullOrEmpty(await result.Request.HeaderValueAsync(Csrf)));
        using var sent = JsonDocument.Parse(result.Request.PostDataBuffer!);
        Assert.True(JsonElement.DeepEquals(expected, sent.RootElement));
        await VisibleAsync(page, browserOrigin is null ? NativeLabel : BrowserLabel);
        Assert.Equal(0, await page.Locator(Secret).CountAsync());
        return await ApplicationEditorBinding.HeadersAsync(result);
    }

    /// <summary>Configures the origin on the browser form and independently builds the exact public-only create contract.</summary>
    private static async Task<JsonElement> SetOriginAsync(IPage page, ApplicationNativeCreate input, string? browserOrigin)
    {
        if (browserOrigin is null)
        {
            Assert.Equal(0, await page.Locator(OriginField).CountAsync());
            return JsonSerializer.SerializeToElement(input, JsonSerializerOptions.Web);
        }
        await page.Locator(OriginField).FillAsync(browserOrigin);
        var expected = new ApplicationBrowserCreate(input.ClientId, input.DisplayName, input.RedirectUris, [browserOrigin]);
        return JsonSerializer.SerializeToElement(expected, JsonSerializerOptions.Web);
    }

    /// <summary>Waits for the exact saved value in the React details view.</summary>
    private static Task VisibleAsync(IPage page, string value) =>
        Assertions.Expect(page.GetByText(value, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
}
