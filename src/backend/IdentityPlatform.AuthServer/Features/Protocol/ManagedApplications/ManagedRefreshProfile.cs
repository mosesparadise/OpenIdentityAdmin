using IdentityPlatform.Core.Features.Configuration;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Enables the bounded native refresh profile for explicitly opted-in managed development issuers only.</summary>
internal static class ManagedRefreshProfile
{
    internal const string Setting = "ManagedRefresh:Enabled";

    /// <summary>Keep managed renewal off unless this issuer explicitly uses the disposable Development profile.</summary>
    internal static void Register(IServiceCollection services, bool localDemo, string? configured, string environment)
    {
        if (LocalDemoProfile.IsEnabled(configured, environment))
        {
            if (!localDemo)
            {
                throw new LocalDemoConfigurationException();
            }
            services.Configure<OpenIddictServerOptions>(Configure);
        }
    }

    /// <summary>Keep native reference storage and encryption with no sliding lifetime or retry grace period.</summary>
    private static void Configure(OpenIddictServerOptions options)
    {
        options.GrantTypes.Add(OpenIddictConstants.GrantTypes.RefreshToken);
        options.Scopes.Add(OpenIddictConstants.Scopes.OfflineAccess);
        options.RefreshTokenReuseLeeway = null;
        options.DisableSlidingRefreshTokenExpiration = true;
        options.UseReferenceRefreshTokens = true;
    }
}
