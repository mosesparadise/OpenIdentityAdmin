using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Publishes exact HTTPS user-directory reads under the bounded management authentication and response owner.</summary>
internal static class UserDirectoryEndpoint
{
    private const string Invalid = "Invalid user directory request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "User directory access is forbidden.";
    private const string Unavailable = "The user directory is unavailable.";

    /// <summary>Authenticates one native bearer, then publishes only after owned read scopes have finished and authority remains current.</summary>
    internal static Task HandleAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, UserDirectoryRules.ApiPath, collection: true);
        var query = ApiReadRequest.Query(http);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var page = await UserDirectoryReader.ReadAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity, query,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, page, StatusCodes.Status200OK, null, budget, () => page.ExpiresAt > clock.GetUtcNow());
    }, status => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    });
}
