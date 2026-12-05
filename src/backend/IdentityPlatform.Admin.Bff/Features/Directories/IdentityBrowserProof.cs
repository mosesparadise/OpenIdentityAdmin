using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Directories;

/// <summary>Issues native antiforgery proof for a fixed purpose on the original live browser generation.</summary>
internal static class IdentityBrowserProof
{
    /// <summary>Checks admission and the durable session before publishing proof to the original generation.</summary>
    internal static Task TokenAsync<T>(HttpContext http, BrowserMutationPurpose purpose, Func<HttpContext, Task> admit, Func<string, T> output, Func<int, string> title) where T : notnull => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        await admit(http);
        var state = await CurrentAsync(http, clock, budget, purpose);
        http.Features.Set(state.Binding);
        var tokens = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http);
        var current = await CurrentAsync(http, clock, budget, purpose);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var proof = output(tokens.RequestToken ?? throw new InvalidOperationException());
        await ApplicationMutationBoundary.WriteAsync(http, proof, StatusCodes.Status200OK, budget,
            () => state.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, title);

    /// <summary>Reads durable session state in a short-lived scope and rechecks the original publication budget after storage cleanup.</summary>
    internal static async Task<ApplicationBrowserState> CurrentAsync(HttpContext http, TimeProvider clock, ApplicationReadBudget budget, BrowserMutationPurpose purpose)
    {
        var state = await ApplicationBrowserState.ReadAsync(http, clock, purpose);
        budget.RequireCurrent();
        return state?.Expiry(clock.GetUtcNow()) is not null ? state : throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
    }
}
