using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Publishes membership data only to the original cookie session that initiated the request.</summary>
internal static class MembershipProxy
{
    private const string Separator = "/";

    /// <summary>Admits the exact same-origin target, enforces proof on a change and forwards one request.</summary>
    internal static Task HandleAsync(HttpContext http, string id, bool remove) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var write = HttpMethods.IsPost(http.Request.Method);
        var suffix = Separator + Uri.EscapeDataString(id) + UserRoleMemberships.Suffix +
            (remove ? UserRoleMemberships.RemovalSuffix : string.Empty);
        IdentityWriteRequest.RequireTarget(http, write ? HttpMethod.Post : HttpMethod.Get, UserDirectoryRules.BrowserPath + suffix);
        var version = UserProfileRequest.ReadVersion(http.Request, write);
        RoleAssignment? assignment = null;
        if (write)
        {
            assignment = await IdentityWriteRequest.BodyAsync<RoleAssignment>(http, value => value.IsValid());
        }
        else
        {
            await IdentityWriteRequest.RequireEmptyAsync(http);
        }
        var state = await UserProfileProxy.AuthorizeAsync(http, clock, budget, write);
        var (details, tag) = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>()
            .MembershipAsync(UserDirectoryRules.ApiPath + suffix, state.Access, id, assignment, version, remove, budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Users);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var receipt = details with
        {
            ExpiresAt = DirectoryProxy.Deadline(details.ExpiresAt, state.Expiry(now), current.Expiry(now), now)
        };
        http.Response.Headers.ETag = tag;
        await ApplicationMutationBoundary.WriteAsync(http, receipt, StatusCodes.Status200OK, budget, () => receipt.ExpiresAt > clock.GetUtcNow());
    }, MembershipProblems.Title);
}
