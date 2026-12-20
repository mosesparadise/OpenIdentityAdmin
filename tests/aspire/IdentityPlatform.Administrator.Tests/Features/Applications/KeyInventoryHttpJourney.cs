using System.Net;
using System.Net.Http.Json;
using IdentityPlatform.Core.Features.KeyInventory;
using IdentityPlatform.Infrastructure.Features.Protection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Require real browser-session, native bearer and current database authority for every inventory request.</summary>
internal static class KeyInventoryHttpJourney
{
    private const string Api = "/api/v1/key-inventory", Browser = "/bff" + Api;
    private const string Read = "keys.read", Other = "configuration.read";
    private const string Active = "Active";
    private static readonly string[] Purposes = ["Signing", "Encryption", "Wrapping"];

    /// <summary>Reuse one signed credential through grant changes, snapshot loss and recovery.</summary>
    internal static async Task VerifyAsync(ApplicationHttpFixture test)
    {
        var journey = test.Environment.Issuer.Account.Journey;
        journey.Clock.Now = DateTimeOffset.UtcNow;
        await ProtectedDocumentHttpTests.SetGrantsAsync(test, [Read]);
        using var response = await test.CatalogueAsync(HttpMethod.Get, Browser, direct: false);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var page = await response.Content.ReadFromJsonAsync<InventoryReport>(TestContext.Current.CancellationToken);
        Assert.NotNull(page);
        Assert.Equal(Purposes, page.Items.Select(row => row.Certificate.Purpose));
        Assert.All(page.Items, item => Assert.Equal(Active, item.Certificate.Role));
        Assert.True(page.ExpiresAt <= test.SignedAccessExpiry);
        var path = Path.Combine(journey.IssuerSettings[InventoryFile.Setting]!, InventoryFile.Name);
        var original = File.ReadAllBytes(path);
        File.WriteAllBytes(path, []);
        using var unavailable = await test.CatalogueAsync(HttpMethod.Get, Browser, direct: false);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.True(unavailable.Headers.CacheControl?.NoStore);
        await ProtectedDocumentHttpTests.SetGrantsAsync(test, [Other]);
        using var forbidden = await test.DirectGetAsync(Api);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        File.WriteAllBytes(path, original);
        using var denied = await test.CatalogueAsync(HttpMethod.Get, Browser, direct: false);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await ProtectedDocumentHttpTests.SetGrantsAsync(test, [Read]);
        using var restored = await test.DirectGetAsync(Api);
        Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
    }
}
