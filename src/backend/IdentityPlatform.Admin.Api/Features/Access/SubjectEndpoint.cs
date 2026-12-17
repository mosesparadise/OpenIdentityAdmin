using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Publishes subject review, job progress and explicit recovery under the original live API authority.</summary>
internal static class SubjectEndpoint
{
    private const string Route = AccessRoutes.Api + SubjectQuery.Route;

    /// <summary>Requires one exact selector and the current grant read capability.</summary>
    internal static Task ReadAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        await ApiReadRequest.RequireReadAsync(http, Route, collection: true);
        if (http.Request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters ||
            SubjectQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) is not { } query)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        try
        {
            var result = await ApiDirectoryRead.ProjectAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
                http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, ApiReadResource.Access,
                (_, db, expiry, token) => SubjectSnapshot.ReviewAsync(db, query.Subject, query.JobId, expiry, token), budget.Token);
            await ApplicationHttpBoundary.PublishAsync(http, result, StatusCodes.Status200OK, null, budget, () => result.ExpiresAt > clock.GetUtcNow());
        }
        catch (ApplicationMutationRejected error) when (error.Failure == ApplicationMutationFailure.Missing)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status404NotFound);
        }
    }, AccessEndpoint.Title);

    /// <summary>Accept exactly one immutable key and a versioned, confirmed intent. No automatic retries.</summary>
    internal static Task SubmitAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (http.Request.Headers[GrantRevocationRules.KeyHeader] is not { Count: 1 } keys || !GrantRevocationRules.TryKey(keys[0], out var key))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        SubjectRevocation input;
        try
        {
            var (bytes, _) = await ApplicationMutationInput.ReadAsync(http, Route, HttpMethods.Post, precondition: false);
            input = ApplicationJson.Parse<SubjectRevocation>(bytes);
            if (!input.Valid())
            {
                throw new InvalidDataException();
            }
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var result = await AccessOperation.ExecuteAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
            new WithdrawSubject(key, input), http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
        await ApplicationHttpBoundary.PublishAsync(http, result, StatusCodes.Status202Accepted, null, budget, () => result.ExpiresAt > clock.GetUtcNow());
    }, AccessEndpoint.Title);
}
