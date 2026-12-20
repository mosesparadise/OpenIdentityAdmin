using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Api.Features.ConfigurationHealth;

/// <summary>Project only current, authorized health observations and finite public errors.</summary>
internal static class ConfigurationEndpoint
{
    private const string ApplicationsRead = "applications.read";
    private const string Invalid = "Invalid configuration health request.", SignIn = "Sign in required.";
    private const string Forbidden = "Configuration health access denied.", Unavailable = "Configuration health unavailable.";

    /// <summary>Keep live grant verification and the entire page under the original API read authority.</summary>
    internal static Task ReadAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, DashboardRules.ApiPath, collection: true);
        if (http.Request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            DashboardQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) is not { } query)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var page = await ApiDirectoryRead.ProjectWithGrantsAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, ApiReadResource.ConfigurationHealth,
            async (_, db, expiry, grants, token) =>
            {
                var result = await DashboardReader.ReadAsync(db, query, clock.GetUtcNow().ToUnixTimeSeconds(), expiry, token);
                return result with
                {
                    CanEvaluate = grants.Contains(DashboardRules.Evaluate),
                    CanReadApplications = grants.Contains(ApplicationsRead),
                    CanReadAudit = grants.Contains(Core.Features.Audit.AuditRules.Permission)
                };
            }, budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, page, StatusCodes.Status200OK, null, budget, () => page.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Keep diagnostic data inside the service boundary.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
