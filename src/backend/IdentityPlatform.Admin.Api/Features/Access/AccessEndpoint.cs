using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Admits access reads and single authorization withdrawal.</summary>
internal static class AccessEndpoint
{
    private const string Invalid = "Invalid access request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "Access denied. Withdrawal requires recent MFA.";
    private const string Conflict = "The review is stale, this key was already used or a job is still active.";
    private const string Missing = "Authorization unavailable.";
    private const string Unavailable = "Access state unavailable. Refresh before resubmitting.";

    /// <summary>Authenticates the original bearer before invoking the owned withdrawal.</summary>
    internal static Task RevokeAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var input = await InputAsync(http, id);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var result = await AccessOperation.ExecuteAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(),
            identity, new WithdrawOne(id, input), http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
        await ApplicationHttpBoundary.PublishAsync(http, result, StatusCodes.Status200OK, null, budget, () => result.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Reads a bounded page under the independent grant or session capability.</summary>
    internal static Task ReadAsync(HttpContext http, string route) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, AccessRoutes.Api + route, collection: true);
        if (http.Request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            AccessQuery.Parse(route, http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) is not { } query)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var page = await ApiDirectoryRead.ProjectAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock,
            route == AccessRoutes.Sessions ? ApiReadResource.Sessions : ApiReadResource.Access,
            (_, db, expiry, token) => AccessReader.ReadAsync(db, route, query, clock.GetUtcNow(), expiry, token), budget.Token);
        await ApplicationHttpBoundary.PublishAsync(http, page, StatusCodes.Status200OK, null, budget, () => page.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Rejects unknown fields, ambiguous payloads and unconfirmed commands.</summary>
    private static async Task<RevokeAccess> InputAsync(HttpContext http, string id)
    {
        try
        {
            var (bytes, _) = await ApplicationMutationInput.ReadAsync(http, AccessRoutes.Api + (AccessRoutes.Path(id) ?? throw new InvalidDataException()), HttpMethods.Post, precondition: false);
            var input = ApplicationJson.Parse<RevokeAccess>(bytes);
            return input.Valid() ? input : throw new InvalidDataException();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Exposes static outcomes without identifiers or database details.</summary>
    internal static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => Missing,
        StatusCodes.Status409Conflict => Conflict,
        _ => Unavailable
    };
}
