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
}
