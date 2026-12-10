using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Preserves the original protected browser session across deletion review, admission, reconciliation and resumption.</summary>
internal static class UserDeletionProxy
{
    /// <summary>Admits one request and publishes its bounded result only after rechecking the same durable generation and credential.</summary>
    internal static Task HandleAsync(HttpContext http, string id, UserDeletionAction action) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        var input = await UserDeletionRequest.ReadAsync(http, id, action);
        var original = await AuthorizeAsync(http, clock, budget, input.Write);
        var result = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().UserDeletionAsync(original.Access, input, budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.UserDeletion);
        if (!original.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var expiry = DirectoryProxy.Deadline(result.ExpiresAt, original.Expiry(now), current.Expiry(now), now);
        var output = result.Bound(id, expiry);
        if (input.Write)
        {
            http.Response.Headers.Location = AccountDeletionRules.StatusPath(id, browser: true);
        }
        else
        {
            http.Response.Headers.ETag = result.Version;
        }
        await ApplicationMutationBoundary.WriteAsync(http, output, input.Write ? StatusCodes.Status202Accepted : StatusCodes.Status200OK, budget, () =>
            expiry > clock.GetUtcNow() && original.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, AccountDeletionProblems.Title);

    /// <summary>Validates the deletion-only native proof without allowing proof acquisition to renew session or MFA authority.</summary>
    private static async Task<ApplicationBrowserState> AuthorizeAsync(HttpContext http, TimeProvider clock, ApplicationReadBudget budget, bool write)
    {
        var state = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.UserDeletion);
        if (write)
        {
            http.Features.Set(state.Binding);
            await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        }
        budget.RequireCurrent();
        return state.Expiry(clock.GetUtcNow()) is not null ? state : throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
    }

    /// <summary>Issues a native purpose-bound proof only on the canonical authenticated deletion token route.</summary>
    internal static Task TokenAsync(HttpContext http) => IdentityBrowserProof.TokenAsync(http, BrowserMutationPurpose.UserDeletion,
        UserDeletionRequest.ProofAsync, token => new UserAntiforgeryToken(token), AccountDeletionProblems.Title);
}
