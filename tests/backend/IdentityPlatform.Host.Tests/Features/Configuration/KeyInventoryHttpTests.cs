using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using InventoryProxy = IdentityPlatform.Admin.Bff.Features.KeyInventory.Setup;
using Microsoft.AspNetCore.Http;
using InventoryApi = IdentityPlatform.Admin.Api.Features.KeyInventory.Setup;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Identity.Permissions;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Check trusted identity binding and HTTP admission separately from live grant resolution.</summary>
public sealed class KeyInventoryHttpTests
{
    /// <summary>Reuse the validated resource issuer including its path and leave default grant assignments unchanged.</summary>
    [Fact]
    public async Task Given_ApiConfiguration_When_RegisteringInventory_Then_UseTheValidationIssuerAndExistingGrant()
    {
        const string issuer = "https://issuer.invalid/tenant/", callback = "https://console.invalid/callback", permission = "keys.read";
        var services = new ServiceCollection().AddApplicationReads(new(issuer), callback);
        await using var provider = services.BuildServiceProvider();
        var profile = provider.GetRequiredService<ApiResourceProfile>();
        Assert.Equal(issuer, profile.Issuer.AbsoluteUri);
        Assert.Equal(callback, profile.Callback);
        Assert.Equal(["Auditor", "PlatformAdministrator"], AdministratorPermissions.Bundles
            .Where(pair => pair.Value.Contains(permission)).Select(pair => pair.Key).Order(StringComparer.Ordinal));
    }

    /// <summary>Reject caller-selected issuers and hidden request bodies before attempting a protected read.</summary>
    [Theory]
    [InlineData("?issuer=other", false, 400)]
    [InlineData("", true, 400)]
    [InlineData("", false, 401)]
    public async Task Given_UntrustedRequest_When_Reading_Then_RejectBeforeAccessingInventory(string query, bool body, int status)
    {
        const string scheme = "https", route = "/api/v1/key-inventory";
        await using var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = scheme;
        context.Request.Path = route;
        context.Request.QueryString = new(query);
        if (body)
        {
            context.Request.Body = new MemoryStream([1]);
        }
        await InventoryApi.ReadAsync(context);
        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }

    /// <summary>Reject cross-site reads and arbitrary filters before sending a credential.</summary>
    [Theory]
    [InlineData("https://other.invalid", "")]
    [InlineData("https://console.invalid", "?")]
    [InlineData("https://console.invalid", "?directory=other")]
    public async Task Given_BrowserRequest_When_TargetIsUntrusted_Then_RejectWithoutForwarding(string origin, string query)
    {
        const string scheme = "https", route = "/bff/api/v1/key-inventory";
        const string issuer = "https://issuer.invalid/", client = "https://console.invalid/";
        var target = new BrowserSessionDestinations(issuer, client);
        await using var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).AddSingleton(target).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Method = HttpMethods.Get;
        context.Request.Scheme = scheme;
        context.Request.Host = new(target.Client.Host);
        context.Request.Path = route;
        context.Request.Headers.Origin = origin;
        context.Request.QueryString = new(query);
        await InventoryProxy.ReadAsync(context);
        Assert.Equal(400, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl.ToString());
    }
}
