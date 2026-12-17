using System.Security.Claims;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Exchange one still-unclaimed pushed request for a protected browser binding under the original deadline.</summary>
internal static class ManagedPushBinding
{
    /// <summary>Never accept an ordinary cached request in place of a pushed request, or the reverse.</summary>
    internal static bool Matches(ClaimsPrincipal principal, bool pushed) =>
        principal.GetClaim(OpenIddictConstants.Claims.Private.RequestTokenType) == (pushed
            ? OpenIddictConstants.RequestTokenTypes.Private.PushedAuthorizationRequest
            : OpenIddictConstants.RequestTokenTypes.Private.CachedAuthorizationRequest);

    /// <summary>The protected selector digest doubles as an unclaimed sentinel only for anonymous pushes.</summary>
    internal static bool Unclaimed(ManagedLoginInteraction row) =>
        row.State == ManagedLoginState.PendingPassword && row.BrowserDigest == row.SelectorDigest && row.Revision == 1;

    /// <summary>Only an initial presentation or a later approved return with the same browser proof may enter.</summary>
    internal static bool Allows(ManagedLoginInteraction row, string? browser, bool pushed) =>
        pushed && Unclaimed(row) || (!pushed || row.State == ManagedLoginState.Approved) &&
        ManagedLoginRules.IsSecret(browser) && row.BrowserDigest == ManagedLoginRules.Digest(browser!);

    /// <summary>Count only additional browser capacity because the push already reserved global and native slots.</summary>
    internal static async ValueTask<string> ClaimAsync(HttpContext http, ProtocolStorageScope scope, ManagedLoginInteraction row, CancellationToken token)
    {
        var headers = http.Response.Headers;
        if (!Unclaimed(row) || headers.SetCookie.Count != 0)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var digest = ManagedLoginRules.Digest(ManagedBrowser.GetOrCreate(http));
        var changed = await scope.Owner.RunAsync(async current =>
        {
            var rows = scope.Owner.Database.Set<ManagedLoginInteraction>();
            if (await rows.LongCountAsync(item => item.BrowserDigest == digest && item.State <= ManagedLoginState.Approved &&
                item.ExpiresAt > row.ObservedAt, current) >= ManagedLoginRules.BrowserLimit)
            {
                return 0;
            }
            return await rows.Where(item => item.SelectorDigest == row.SelectorDigest && item.BrowserDigest == row.SelectorDigest &&
                item.Revision == row.Revision && item.State == ManagedLoginState.PendingPassword)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.BrowserDigest, digest)
                    .SetProperty(item => item.Revision, item => item.Revision + 1), current);
        }, token, write: true);
        if (changed != 1 || headers.SetCookie is not { Count: 1 } cookies || cookies[0] is not { } issued)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        row.BrowserDigest = digest;
        row.Revision++;
        return issued;
    }
}
