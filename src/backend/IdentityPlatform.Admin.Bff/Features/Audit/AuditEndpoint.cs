using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Admin.Bff.Features.Audit;

/// <summary>Restrict investigation to the same authenticated browser generation before and after each read.</summary>
internal static class AuditEndpoint
{
    private const string Invalid = "Invalid audit filters.", SignIn = "Sign in required.";
    private const string Forbidden = "Audit access denied.", Unavailable = "Audit history unavailable.";

    /// <summary>Require exact browser framing and expose only a locally validated page with the shorter deadline.</summary>
    internal static Task ReadAsync(HttpContext http) => DirectoryProxy.ReadAsync<AuditPage, AuditQuery>(http, async () =>
    {
        await DirectoryProxy.RequireAsync(http, AuditRules.BrowserPath);
        return AuditQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!)), browser: true) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }, (transport, access, query, token) => query.Journal is null
        ? transport.ReadAuditAsync(access, query, token)
        : SessionAuditReader.ReadAsync(http.RequestServices, transport, access, query, token),
        (page, expiry) => page with { ExpiresAt = expiry }, status => status switch
        {
            StatusCodes.Status400BadRequest => Invalid,
            StatusCodes.Status401Unauthorized => SignIn,
            StatusCodes.Status403Forbidden => Forbidden,
            _ => Unavailable
        });
}
