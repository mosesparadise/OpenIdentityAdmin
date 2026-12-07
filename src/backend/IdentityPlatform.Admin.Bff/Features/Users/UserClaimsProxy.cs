using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Publishes managed claim assignments only to the original browser session under an independent proof purpose.</summary>
internal static class UserClaimsProxy
{
    private const string Separator = "/";

    /// <summary>Admits one exact claim request, validates its response and preserves the earliest authority deadline.</summary>
    internal static Task HandleAsync(HttpContext http, string id) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var write = HttpMethods.IsPost(http.Request.Method);
        var suffix = Separator + Uri.EscapeDataString(id) + UserClaimAssignments.Suffix;
        IdentityWriteRequest.RequireTarget(http, write ? HttpMethod.Post : HttpMethod.Get, UserDirectoryRules.BrowserPath + suffix);
        var version = UserProfileRequest.ReadVersion(http.Request, write);
        var input = await InputAsync(http, write);
        var state = await AuthorizeAsync(http, clock, budget, write);
        var (details, tag) = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>()
            .AccountActionAsync<AssignUserClaim, UserClaimAssignments>(UserDirectoryRules.ApiPath + suffix, state.Access, input, version,
                value => value.IsValid(id) && value.DecisionExpiresAtUtc.Offset == TimeSpan.Zero &&
                    (input is null || value.Assignments.Contains(input)), budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.UserClaims);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var receipt = details with
        {
            DecisionExpiresAtUtc = DirectoryProxy.Deadline(details.DecisionExpiresAtUtc, state.Expiry(now), current.Expiry(now), now)
        };
        http.Response.Headers.ETag = tag;
        await ApplicationMutationBoundary.WriteAsync(http, receipt, StatusCodes.Status200OK, budget, () =>
            receipt.DecisionExpiresAtUtc > clock.GetUtcNow() && state.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, ClaimProblems.Title);

    /// <summary>Accepts only the bounded closed selection for writes and no body or proof header for reads.</summary>
    private static async Task<AssignUserClaim?> InputAsync(HttpContext http, bool write)
    {
        if (write)
        {
            return await IdentityWriteRequest.BodyAsync<AssignUserClaim>(http, input => input.IsValid());
        }
        await IdentityWriteRequest.RequireEmptyAsync(http);
        return null;
    }

    /// <summary>Validates native antiforgery against the claim family and the same retained browser credential.</summary>
    private static async Task<ApplicationBrowserState> AuthorizeAsync(HttpContext http, TimeProvider clock, ApplicationReadBudget budget, bool write)
    {
        var state = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.UserClaims);
        if (write)
        {
            http.Features.Set(state.Binding);
            await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        }
        budget.RequireCurrent();
        if (state.Expiry(clock.GetUtcNow()) is null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        return state;
    }

    /// <summary>Issues a claim-specific proof only through the literal bodyless same-origin token route.</summary>
    internal static Task TokenAsync(HttpContext http) => IdentityBrowserProof.TokenAsync(http, BrowserMutationPurpose.UserClaims,
        context => UserProfileRequest.TokenAsync(context, UserClaimAssignments.Suffix), token => new UserAntiforgeryToken(token), ClaimProblems.Title);
}
