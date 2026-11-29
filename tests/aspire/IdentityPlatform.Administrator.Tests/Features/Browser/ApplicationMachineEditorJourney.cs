using System.Globalization;
using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Uses a single React-created machine registration from initial scope denial through assigned orders access.</summary>
internal static class ApplicationMachineEditorJourney
{
    private const string Applications = "/applications";
    private const char PathSeparator = '/';
    private const string Collection = ApplicationHttpFixture.Collection + "/";
    private const string Register = "/bff/api/v1/applications/machine-registrations";
    private const string Create = "Create application";
    private const string Profile = "#editor-profile";
    private const string Machine = "machine";
    private const string KeyedMachine = "keyed-machine";
    private const string KeyRegistration = "/bff/api/v1/applications/machine-key-registrations";
    private const string ClientField = "#editor-clientId";
    private const string DisplayField = "#editor-displayName";
    private const string ExpiryField = "#editor-credentialExpiresAt";
    private const string Client = "browser-orders-service";
    private const string Display = "Order indexing service";
    private const string Secret = "#created-client-secret";
    private const string Hide = "I’ve saved it — hide secret";
    private const string Details = "View details for ";
    private const string Integration = "Client integration settings";
    private const string Example = "pre.integration-example";
    private const string Choice = "orders.read — Read updated orders";
    private const string Confirmation = "#assignment-confirm";
    private const string Save = "Save scope assignment";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string ETag = "ETag";
    private const string Precondition = "If-Match";
    private const int LifetimeMinutes = 30;
    private const int InitialRevision = 1;

    /// <summary>Signs in with password and MFA, provisions the catalogue and proves when the saved service can request orders access.</summary>
    internal static async Task RunAsync(BootstrapFixture fixture, string provider, bool useSigningKey = false)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock);
        await using var browser = await BrowserSession.CreateAsync();
        var page = await browser.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        var origin = environment.Profile.ClientUri;
        await CreateCatalogueAsync(environment, page);
        using var signer = useSigningKey ? new NativeAssertionMaterial() : null;
        var publicKey = signer is null ? null : KeyedApplicationTest.PublicKey(signer);
        var (secret, version) = await RegisterAsync(page, origin, clock.Now, publicKey);
        var (id, clientId) = await ReadRegistrationAsync(page, origin, version, secret);
        if (signer is not null)
        {
            await ApplicationMachinePublicKey.RequireStoredAsync(environment, id, signer.Policy.Key);
        }
        using var issuer = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = environment.Profile.Issuer };
        Func<Task<HttpResponseMessage>> exchange = signer is null
            ? () => MachineClientProtocol.TokenAsync(issuer, clientId, ManagedConsentTest.ApiScope, secret!)
            : () => MachineClientProtocol.SignedTokenAsync(issuer, clientId,
                signer.Sign(clock.Now.ToUnixTimeSeconds(), audience: environment.Profile.Issuer.AbsoluteUri, clientId: clientId));
        using var denied = await exchange();
        // The scope exists in the catalogue, so OpenIddict enforces the client’s native scope permission.
        await MachineClientProtocol.RequireErrorAsync(denied, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidRequest);
        await AssignAsync(page, origin, id, version);
        using var granted = await exchange();
        await MachineClientProtocol.RequireAccessAsync(issuer, granted, id);
    }

    /// <summary>Creates the orders audience and scope through catalogue forms, resolving the saved audience ID for the scope selector.</summary>
    private static async Task CreateCatalogueAsync(BrowserHttpsFixture environment, IPage page)
    {
        var origin = environment.Profile.ClientUri;
        await CatalogueBrowserJourney.CreateAudienceAsync(page, origin, ManagedConsentTest.Resource);
        await using var observer = environment.Issuer.Account.CreateScope();
        var database = observer.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = await database.Set<ApiAudience>().Where(row => row.Resource == ManagedConsentTest.Resource)
            .Select(row => row.Id).SingleAsync(TestContext.Current.CancellationToken);
        await CatalogueBrowserJourney.CreateScopeAsync(page, origin, id, ManagedConsentTest.ApiScope);
    }

    /// <summary>Registers the chosen service credential and captures the strong creation version before reopening the application.</summary>
    private static async Task<(string? Secret, string Version)> RegisterAsync(IPage page, Uri origin, DateTimeOffset now, ApplicationPublicKey? publicKey)
    {
        await page.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        await Button(page, Create).ClickAsync();
        await page.Locator(Profile).SelectOptionAsync(publicKey is null ? Machine : KeyedMachine);
        await page.Locator(ClientField).FillAsync(Client);
        await page.Locator(DisplayField).FillAsync(Display);
        var expiry = now.AddMinutes(LifetimeMinutes).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        await page.Locator(ExpiryField).FillAsync(expiry);
        if (publicKey is not null)
        {
            await ApplicationMachinePublicKey.FillAsync(page, publicKey);
        }
        var endpoint = new Uri(origin, publicKey is null ? Register : KeyRegistration).AbsoluteUri;
        var created = await page.RunAndWaitForResponseAsync(() => Button(page, Create).ClickAsync(),
            response => response.Request.Method == HttpMethod.Post.Method && response.Url == endpoint);
        Assert.Equal((int)HttpStatusCode.Created, created.Status);
        Assert.False(string.IsNullOrEmpty(await created.Request.HeaderValueAsync(Csrf)));
        var version = await ApplicationEditorBinding.HeadersAsync(created);
        if (publicKey is not null)
        {
            await ApplicationMachinePublicKey.RequireCreatedAsync(page, created.Request, new(new(Client, Display, expiry), publicKey));
            Assert.Equal(0, await page.Locator(Secret).CountAsync());
            return (null, version);
        }
        var output = page.Locator(Secret);
        await Assertions.Expect(output).ToBeVisibleAsync();
        var secret = await output.InputValueAsync();
        ApplicationEditorBinding.Secret(secret);
        await Button(page, Hide).ClickAsync();
        Assert.Equal(0, await page.Locator(Secret).CountAsync());
        await BrowserSecretOracle.StorageAsync(page, [secret]);
        return (secret, version);
    }

    /// <summary>Reopens the saved application and binds its opaque ID, creation ETag and visible client integration settings.</summary>
    private static async Task<(string Id, string ClientId)> ReadRegistrationAsync(IPage page, Uri origin, string version, string? secret)
    {
        await page.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        var collection = new Uri(origin, Collection).AbsoluteUri;
        var details = await page.RunAndWaitForResponseAsync(() => Button(page, Details + Client).ClickAsync(),
            response => response.Request.Method == HttpMethod.Get.Method && response.Url.StartsWith(collection, StringComparison.Ordinal) &&
                !response.Url[collection.Length..].Contains(PathSeparator));
        Assert.Equal((int)HttpStatusCode.OK, details.Status);
        Assert.Equal(version, await details.HeaderValueAsync(ETag));
        var id = Uri.UnescapeDataString(details.Url[collection.Length..]);
        Assert.Equal(ApplicationEditorBinding.Version(id, InitialRevision), version);
        await page.GetByText(Integration, new()
        {
            Exact = true
        }).ClickAsync();
        var settings = await page.Locator(Example).InnerTextAsync();
        if (secret is not null)
        {
            BrowserSecretOracle.RequireAbsent([settings], [secret]);
        }
        using var example = JsonDocument.Parse(settings);
        var clientId = example.RootElement.GetProperty(OpenIddictConstants.Parameters.ClientId).GetString();
        Assert.Equal(Client, clientId);
        Assert.Equal(OpenIddictConstants.GrantTypes.ClientCredentials, example.RootElement.GetProperty(OpenIddictConstants.Parameters.GrantType).GetString());
        if (secret is null)
        {
            ApplicationMachinePublicKey.RequireIntegration(example.RootElement, Client);
        }
        return (id, clientId!);
    }

    /// <summary>Confirms the requested scope on the saved registration and observes the versioned BFF write before the second exchange.</summary>
    private static async Task AssignAsync(IPage page, Uri origin, string id, string version)
    {
        await page.GetByLabel(Choice, new()
        {
            Exact = true
        }).CheckAsync();
        await page.Locator(Confirmation).CheckAsync();
        var endpoint = new Uri(origin, ApplicationScopeHttpTests.Path(id)).AbsoluteUri;
        var saved = await page.RunAndWaitForResponseAsync(() => Button(page, Save).ClickAsync(),
            response => response.Request.Method == HttpMethod.Put.Method && response.Url == endpoint);
        Assert.Equal((int)HttpStatusCode.OK, saved.Status);
        Assert.Equal(version, await saved.Request.HeaderValueAsync(Precondition));
        Assert.False(string.IsNullOrEmpty(await saved.Request.HeaderValueAsync(Csrf)));
    }

    /// <summary>Finds the exact accessible button in the active form or application list.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
