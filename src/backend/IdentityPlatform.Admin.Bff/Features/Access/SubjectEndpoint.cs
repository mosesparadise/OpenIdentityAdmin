using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;

namespace IdentityPlatform.Admin.Bff.Features.Access;

/// <summary>Accepts one exact selector or a confirmed, keyed decision bound to the grant browser proof.</summary>
internal static class SubjectEndpoint
{
    private const string Route = AccessRoutes.Browser + SubjectQuery.Route;

    /// <summary>Construct the upstream query from one validated identifier.</summary>
    internal static Task ReadAsync(HttpContext http) => DirectoryProxy.ReadAsync<SubjectReview, SubjectQuery>(http, async () =>
    {
        await DirectoryProxy.RequireAsync(http, Route);
        return SubjectQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!))) ??
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
    }, (transport, access, query, token) => transport.SubjectAsync(access, query, token),
        (review, expiry) => review with { ExpiresAt = expiry }, AccessEndpoint.Title);

    /// <summary>Never generate a replacement idempotency key or retry a command on behalf of the operator.</summary>
    internal static Task SubmitAsync(HttpContext http) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        AccessEndpoint.RequireTarget(http, HttpMethod.Post, Route);
        if (http.Request.Headers[GrantRevocationRules.KeyHeader] is not { Count: 1 } keys || !GrantRevocationRules.TryKey(keys[0], out var key))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var input = await IdentityWriteRequest.BodyAsync<SubjectRevocation>(http, value => value.Valid());
        await IdentityBrowserProof.SendAsync(http, budget, clock, BrowserMutationPurpose.Grants, (transport, access, token) => transport.SubjectAsync(access, key, input, token),
            (review, expiry) => review with { ExpiresAt = expiry }, StatusCodes.Status202Accepted);
    }, AccessEndpoint.Title);
}
