using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;

/// <summary>Release only locally validated observations within the same authenticated browser generation.</summary>
internal static class ConfigurationEndpoint
{
    private const string Invalid = "Invalid configuration health request.", SignIn = "Sign in required.";
    private const string Forbidden = "Configuration health access denied.", Unavailable = "Configuration health unavailable.";

    /// <summary>Verify same-origin framing and shorten the deadline to the browser session when necessary.</summary>
    internal static Task ReadAsync(HttpContext http) => DirectoryProxy.ReadAsync<DashboardPage, DashboardQuery>(http, async () =>
    {
        await DirectoryProxy.RequireAsync(http, DashboardRules.BrowserPath);
        return DashboardQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }, (transport, access, query, token) => transport.ReadHealthAsync(access, query, token),
        (page, expiry) => page with { ExpiresAt = expiry }, status => status switch
        {
            StatusCodes.Status400BadRequest => Invalid,
            StatusCodes.Status401Unauthorized => SignIn,
            StatusCodes.Status403Forbidden => Forbidden,
            _ => Unavailable
        });
}
