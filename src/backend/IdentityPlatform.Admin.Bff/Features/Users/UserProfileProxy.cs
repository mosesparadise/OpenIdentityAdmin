using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Authorizes browser transport locally while leaving current account permission and mutation MFA enforcement to the API.</summary>
internal static class UserProfileProxy
{
    private const string Invalid = "Invalid user profile request.";
    private const string SignIn = "Sign in again to manage users.";
    private const string Forbidden = "User profile access is forbidden.";
    private const string Missing = "The user is unavailable.";
    private const string Conflict = "This account cannot be managed with the requested profile.";
    private const string Reload = "Reload the user profile before submitting a change.";
    private const string Unavailable = "The user profile result is unavailable. Do not automatically resubmit.";

    /// <summary>Uses a single bounded send and releases successful profile data only to the original authenticated browser generation.</summary>
    internal static Task HandleAsync(HttpContext http, HttpMethod method, string? id = null) =>
        ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
        {
            var input = await UserProfileRequest.ReadAsync(http, method, id);
            var state = await CurrentAsync(http, clock, budget);
            if (input.Input is not null)
            {
                http.Features.Set(state.Binding);
                await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
            }
            budget.RequireCurrent();
            if (state.Expiry(clock.GetUtcNow()) is null)
            {
                throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
            }
            var result = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().UserProfileAsync(state.Access, input, budget.Token);
            var current = await CurrentAsync(http, clock, budget);
            var now = clock.GetUtcNow();
            if (!state.Same(current) || state.Expiry(now) is not { } originalExpiry || current.Expiry(now) is not { } currentExpiry)
            {
                throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
            }
            if (result.Details is null)
            {
                throw new ApplicationProxyRejected(result.Status);
            }
            var details = result.Details with
            {
                ExpiresAt = new[] { originalExpiry, currentExpiry, result.Details.ExpiresAt }.Min()
            };
            http.Response.Headers.ETag = result.Version;
            await ApplicationMutationBoundary.WriteAsync(http, details, result.Status, budget, () => details.ExpiresAt > clock.GetUtcNow() &&
                state.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
        }, Title);

    /// <summary>Issues a native user-purpose request token after observing the same live browser and server-held credential twice.</summary>
    internal static Task TokenAsync(HttpContext http) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        await UserProfileRequest.TokenAsync(http);
        var state = await CurrentAsync(http, clock, budget);
        http.Features.Set(state.Binding);
        var tokens = http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http);
        var current = await CurrentAsync(http, clock, budget);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var output = new UserAntiforgeryToken(tokens.RequestToken ?? throw new InvalidOperationException());
        await ApplicationMutationBoundary.WriteAsync(http, output, StatusCodes.Status200OK, budget,
            () => state.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }, Title);

    /// <summary>Reads durable session state in a short-lived scope and rechecks the original publication budget after storage cleanup.</summary>
    private static async Task<ApplicationBrowserState> CurrentAsync(HttpContext http, TimeProvider clock, ApplicationReadBudget budget)
    {
        var state = await ApplicationBrowserState.ReadAsync(http, clock, BrowserMutationPurpose.Users);
        budget.RequireCurrent();
        return state?.Expiry(clock.GetUtcNow()) is not null ? state : throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
    }

    /// <summary>Maps finite statuses to static problems without disclosing personal data or remote failure content.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => Missing,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status412PreconditionFailed or StatusCodes.Status428PreconditionRequired => Reload,
        _ => Unavailable
    };
}

/// <summary>Supplies the native antiforgery request token paired with the secure browser cookie.</summary>
internal sealed record UserAntiforgeryToken(string RequestToken);
