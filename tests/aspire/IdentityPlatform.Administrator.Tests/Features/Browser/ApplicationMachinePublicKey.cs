using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Playwright;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Checks the public-only registration contract and the saved signing settings displayed to the service owner.</summary>
internal static class ApplicationMachinePublicKey
{
    private const string KeyId = "#editor-kid";
    private const string Modulus = "#editor-modulus";
    private const string Exponent = "#editor-exponent";
    private const string Registered = "Key registered (UTC)";

    /// <summary>Enters the three operator-supplied public parameters in the shipped editor.</summary>
    internal static async Task FillAsync(IPage page, ApplicationPublicKey key)
    {
        await page.Locator(KeyId).FillAsync(key.Kid);
        await page.Locator(Modulus).FillAsync(key.N);
        await page.Locator(Exponent).FillAsync(key.E);
    }

    /// <summary>Requires the exact approved request shape and waits for the editor to render the saved key metadata.</summary>
    internal static async Task RequireCreatedAsync(IPage page, IRequest request, ApplicationKeyMachineCreate expected)
    {
        using var posted = JsonDocument.Parse(request.PostDataBuffer!);
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected, JsonSerializerOptions.Web), posted.RootElement));
        await Assertions.Expect(page.GetByText(Registered, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
    }

    /// <summary>Reads the native registration by its editor-bound ID and matches its only public key to the service's key.</summary>
    internal static async Task RequireStoredAsync(BrowserHttpsFixture environment, string id, AdministratorPublicKey expected)
    {
        await using var observer = environment.Issuer.Account.CreateScope();
        var database = observer.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var stored = await database.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().Where(row => row.Id == id)
            .Select(row => row.JsonWebKeySet).SingleAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(stored);
        var keys = new JsonWebKeySet(stored);
        Assert.Empty(keys.AdditionalData);
        var key = Assert.Single(keys.Keys);
        Assert.True(expected.Matches(key));
    }

    /// <summary>Requires the reopened service example to identify only the saved client, grant, proof method and algorithm.</summary>
    internal static void RequireIntegration(JsonElement settings, string clientId)
    {
        var expected = new
        {
            client_id = clientId,
            grant_type = OpenIddictConstants.GrantTypes.ClientCredentials,
            token_endpoint_auth_method = OpenIddictConstants.ClientAuthenticationMethods.PrivateKeyJwt,
            token_endpoint_auth_signing_alg = SecurityAlgorithms.RsaSha256
        };
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(expected), settings));
    }
}
