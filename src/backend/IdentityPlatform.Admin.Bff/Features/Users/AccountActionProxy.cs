using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Publishes account status only to the original cookie session that initiated the request.</summary>
internal static class AccountActionProxy
{
    private const string Separator = "/";

    /// <summary>Admits the exact same-origin target, enforces proof on a change and forwards one request.</summary>
    internal static Task HandleAsync<TInput, TDetails>(HttpContext http, string id, string action, Func<TInput, bool> confirmed,
        Func<TDetails, bool, bool> valid, Func<TDetails, DateTimeOffset> expiry, Func<TDetails, DateTimeOffset, TDetails> bound,
        Func<int, string> title) where TInput : class where TDetails : class => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var write = HttpMethods.IsPost(http.Request.Method);
        var suffix = Separator + Uri.EscapeDataString(id) + action;
        IdentityWriteRequest.RequireTarget(http, write ? HttpMethod.Post : HttpMethod.Get, UserDirectoryRules.BrowserPath + suffix);
        var version = UserProfileRequest.ReadVersion(http.Request, write);
        TInput? input = null;
        if (write)
        {
            input = await IdentityWriteRequest.BodyAsync(http, confirmed);
        }
        else
        {
            await IdentityWriteRequest.RequireEmptyAsync(http);
        }
        var state = await UserProfileProxy.AuthorizeAsync(http, clock, budget, write);
        var (details, tag) = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>()
            .AccountActionAsync<TInput, TDetails>(UserDirectoryRules.ApiPath + suffix, state.Access, input, version, details => valid(details, write), budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Users);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var limit = DirectoryProxy.Deadline(expiry(details), state.Expiry(now), current.Expiry(now), now);
        http.Response.Headers.ETag = tag;
        await ApplicationMutationBoundary.WriteAsync(http, bound(details, limit), StatusCodes.Status200OK, budget, () => limit > clock.GetUtcNow());
    }, title);

    /// <summary>Validates disablement status and bounds the returned response to this browser generation.</summary>
    internal static Task DisableAsync(HttpContext http, string id) => HandleAsync<DisableUser, AccountStatus>(http, id, DisableUser.Suffix,
        input => input.IsValid(), (status, write) => status.IsValid(id) && (!write || !status.Enabled), status => status.ExpiresAt,
        (status, expires) => status with { ExpiresAt = expires }, DisablementProblems.Title);

    /// <summary>Admits unlock only with a current cookie proof and an enabled, unlocked success receipt.</summary>
    internal static Task UnlockAsync(HttpContext http, string id) => HandleAsync<UnlockUser, AccountLockout>(http, id, UnlockUser.Suffix,
        input => input.Confirmed, (status, write) => status.IsValid(id) && (!write || status.Enabled && !status.Locked), status => status.ExpiresAt,
        (status, expires) => status with { ExpiresAt = expires }, UnlockProblems.Title);

    /// <summary>Forwards a reviewed recovery request and a generic account acknowledgement.</summary>
    internal static Task RecoveryAsync(HttpContext http, string id) => HandleAsync<RequestUserRecovery, AccountStatus>(http, id, RequestUserRecovery.Suffix,
        input => input.Confirmed, (status, _) => status.IsValid(id), status => status.ExpiresAt,
        (status, expires) => status with { ExpiresAt = expires }, RecoveryProblems.Title);
}
