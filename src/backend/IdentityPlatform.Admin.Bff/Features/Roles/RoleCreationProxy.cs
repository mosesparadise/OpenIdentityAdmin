using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Roles;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Forwards a role creation once using a live cookie session and role-specific proof.</summary>
internal static class RoleCreationProxy
{
    internal const string ProofPath = "/antiforgery/token";
    private const string Invalid = "Invalid role creation request.";
    private const string SignIn = "Sign in to create a role.";
    private const string Forbidden = "Role creation requires current authority and recent MFA.";
    private const string Conflict = "The role name or catalogue capacity conflicts with this request.";
    private const string Unavailable = "Role creation could not be confirmed. Check the directory before resubmitting.";

    /// <summary>Validates the bound proof and rechecks the original browser generation after a single upstream send.</summary>
    internal static Task HandleAsync(HttpContext http) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        RequireTarget(http, HttpMethod.Post, RoleDirectoryRules.BrowserPath);
        var input = await IdentityWriteRequest.BodyAsync<RoleCreation>(http, value => value.IsValid());
        var state = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Roles);
        http.Features.Set(state.Binding);
        await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http);
        budget.RequireCurrent();
        if (state.Expiry(clock.GetUtcNow()) is null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var result = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().CreateRoleAsync(state.Access, input, budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.Roles);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        var now = clock.GetUtcNow();
        var receipt = result with
        {
            ExpiresAt = DirectoryProxy.Deadline(result.ExpiresAt, state.Expiry(now), current.Expiry(now), now)
        };
        await ApplicationMutationBoundary.WriteAsync(http, receipt, StatusCodes.Status201Created, budget, () => receipt.ExpiresAt > clock.GetUtcNow());
    }, Title);

    /// <summary>Issues the request token for the single, literal role proof route.</summary>
    internal static Task TokenAsync(HttpContext http) => IdentityBrowserProof.TokenAsync(http, BrowserMutationPurpose.Roles, context =>
    {
        RequireTarget(context, HttpMethod.Get, RoleDirectoryRules.BrowserPath + ProofPath);
        return IdentityWriteRequest.RequireEmptyAsync(context);
    }, token => new RoleAntiforgeryToken(token), Title);

    /// <summary>Disallows version preconditions on a create and on proof acquisition.</summary>
    private static void RequireTarget(HttpContext http, HttpMethod method, string path)
    {
        IdentityWriteRequest.RequireTarget(http, method, path);
        if (http.Request.Headers.IfMatch.Count != 0)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Maps only the finite statuses returned by role creation.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status409Conflict => Conflict,
        _ => Unavailable
    };
}

/// <summary>Pairs a request token with the browser's secure native antiforgery cookie.</summary>
internal sealed record RoleAntiforgeryToken(string RequestToken);
