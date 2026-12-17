using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Access;

/// <summary>Forwards an access withdrawal once using a live cookie session and purpose-specific proof.</summary>
internal static class AccessEndpoint
{
    /// <summary>Parses filters after validating the exact browser target and applies the original browser deadline.</summary>
    internal static Task ReadAsync(HttpContext http, string route) => DirectoryProxy.ReadAsync<AccessPage, AccessQuery>(http, async () =>
    {
        await DirectoryProxy.RequireAsync(http, AccessRoutes.Browser + route);
        return AccessQuery.Parse(route, http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }, (transport, access, query, token) => transport.ReadAccessAsync(access, route, query, token),
        (page, expiry) => page with { ExpiresAt = expiry }, Title);

    private const string Conflict = "Review the current job and grants before confirming again.";
    private const string Invalid = "Invalid access request.";
    private const string SignIn = "Sign in to manage access.";
    private const string Forbidden = "Access denied. Withdrawal requires recent MFA.";
    private const string Missing = "Authorization unavailable.";
    private const string Unavailable = "Access state unavailable. Refresh before resubmitting.";

    /// <summary>Validates the bound proof and rechecks the original browser generation after a single upstream send.</summary>
    internal static Task RevokeAsync(HttpContext http, string id) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        RequireTarget(http, HttpMethod.Post, AccessRoutes.Browser + (AccessRoutes.Path(id) ?? throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest)));
        var input = await IdentityWriteRequest.BodyAsync<RevokeAccess>(http, value => value.Valid());
        await SendAsync(http, budget, clock, (transport, access, token) => transport.RevokeAccessAsync(access, id, input, token),
            (result, expiry) => result with { ExpiresAt = expiry }, StatusCodes.Status200OK);
    }, Title);

    /// <summary>Keep the browser generation, antiforgery validation and deadline common to both withdrawal commands.</summary>
    internal static async Task SendAsync<T>(HttpContext http, ApplicationReadBudget budget, TimeProvider clock,
        Func<ApplicationProxyTransport, BrowserAccessCredential, CancellationToken, Task<T>> send,
        Func<T, DateTimeOffset, T> restrict, int status) where T : IDirectoryObservation
    {
        var state = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Grants);
        http.Features.Set(state.Binding);
        await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        budget.RequireCurrent();
        if (state.Expiry(clock.GetUtcNow()) is null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var result = await send(http.RequestServices.GetRequiredService<ApplicationProxyTransport>(), state.Access, budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Grants);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var receipt = restrict(result, DirectoryProxy.Deadline(result.ExpiresAt, state.Expiry(now), current.Expiry(now), now));
        await ApplicationMutationBoundary.WriteAsync(http, receipt, status, budget, () => receipt.ExpiresAt > clock.GetUtcNow());
    }

    /// <summary>Issues the request token for the single, literal grant proof route.</summary>
    internal static Task TokenAsync(HttpContext http) => IdentityBrowserProof.TokenAsync(http, BrowserMutationPurpose.Grants, context =>
    {
        RequireTarget(context, HttpMethod.Get, AccessRoutes.Browser + AccessRoutes.Proof);
        return IdentityWriteRequest.RequireEmptyAsync(context);
    }, token => new AccessAntiforgeryToken(token), Title);

    /// <summary>Disallows version preconditions on withdrawal and on proof acquisition.</summary>
    internal static void RequireTarget(HttpContext http, HttpMethod method, string path)
    {
        IdentityWriteRequest.RequireTarget(http, method, path);
        if (http.Request.Headers.IfMatch.Count != 0)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Maps only the finite statuses returned by access withdrawal.</summary>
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

/// <summary>Pairs a request token with the browser's secure native antiforgery cookie.</summary>
internal sealed record AccessAntiforgeryToken(string RequestToken);
