using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Admin.Api.Features.Audit;

/// <summary>Requires the live audit permission inside each rollback-only platform read.</summary>
internal static class AuditEndpoint
{
    private const string Invalid = "Invalid audit filters.", SignIn = "Sign in required.";
    private const string Forbidden = "Audit access denied.", Unavailable = "Audit history unavailable.";

    /// <summary>Verify framing, authenticate the bearer and publish only before the original authority deadline.</summary>
    internal static Task ReadAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, AuditRules.ApiPath, collection: true);
        if (http.Request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            AuditQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) is not { } query)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var page = await ApiDirectoryRead.ProjectAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, ApiReadResource.Audit,
            (_, db, expiry, token) => AuditReader.ReadAsync(db, query, clock.GetUtcNow(), expiry, token), budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, page, StatusCodes.Status200OK, null, budget, () => page.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Check live audit authority without querying or accepting session data.</summary>
    internal static Task AccessAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, SessionAuditRules.Path, collection: false);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var access = await ApiDirectoryRead.ProjectAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, ApiReadResource.Audit,
            (_, _, expiry, _) => Task.FromResult(new SessionAuditAccess(expiry)), budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, access, StatusCodes.Status200OK, null, budget, () => access.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Keep errors independent of the authority or data source.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
