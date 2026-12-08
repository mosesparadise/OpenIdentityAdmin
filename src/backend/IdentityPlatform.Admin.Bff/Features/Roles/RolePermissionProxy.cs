using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Antiforgery;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Rechecks the original browser generation around one independently authorized role permission request.</summary>
internal static class RolePermissionProxy
{
    private const string ConfirmationPath = "/account/administrator/roles/permissions/confirm?Intent=";
    private const string Invalid = "Invalid role permission request.";
    private const string SignIn = "Sign in again to review role permissions.";
    private const string Forbidden = "Role permission administration requires both current grants.";
    private const string Missing = "The role is unavailable for permission administration.";
    private const string Conflict = "This permission change cannot be prepared. Reload the role.";
    private const string Stale = "Reload the role permissions before preparing a change.";
    private const string Unavailable = "The permission request could not be confirmed. Reconcile before preparing another change.";

    /// <summary>Validates the independent proof for preparation and publishes only under unchanged current browser authority.</summary>
    internal static Task HandleAsync(HttpContext http, string id) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        var input = await RolePermissionRequest.ReadAsync(http, id);
        var state = await AuthorizeAsync(http, clock, budget, input.Change is not null);
        var result = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().RolePermissionsAsync(state.Access, input, budget.Token);
        var current = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.RolePermissions);
        if (!state.Same(current))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
        await PublishAsync(http, result, state, current, budget, clock);
    }, Title);

    /// <summary>Rechecks the retained credential after native purpose-bound proof validation without accepting password or TOTP data.</summary>
    private static async Task<ApplicationBrowserState> AuthorizeAsync(HttpContext http, TimeProvider clock, ApplicationReadBudget budget, bool prepare)
    {
        var state = await IdentityBrowserProof.CurrentAsync(http, clock, budget, BrowserMutationPurpose.RolePermissions);
        if (prepare)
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

    /// <summary>Bounds both outcomes and constructs the issuer URL from configured identity and a validated opaque handle.</summary>
    private static Task PublishAsync(HttpContext http, RolePermissionResult result, ApplicationBrowserState original,
        ApplicationBrowserState current, ApplicationReadBudget budget, TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        var sourceExpiry = result.Review?.ExpiresAt ?? result.Pending?.ExpiresAt ?? throw new InvalidDataException();
        var expiry = DirectoryProxy.Deadline(sourceExpiry, original.Expiry(now), current.Expiry(now), now);
        object receipt;
        var status = StatusCodes.Status200OK;
        if (result.Review is { } review)
        {
            http.Response.Headers.ETag = result.Version;
            receipt = review with
            {
                ExpiresAt = expiry
            };
        }
        else
        {
            var issuer = http.RequestServices.GetRequiredService<BrowserSessionDestinations>().Issuer;
            var destination = new Uri(issuer, ConfirmationPath + result.Pending!.Handle);
            receipt = new BrowserRolePermissionPending(destination.AbsoluteUri, expiry);
            status = StatusCodes.Status202Accepted;
        }
        return ApplicationMutationBoundary.WriteAsync(http, receipt, status, budget, () => expiry > clock.GetUtcNow() &&
            original.Expiry(clock.GetUtcNow()) is not null && current.Expiry(clock.GetUtcNow()) is not null);
    }

    /// <summary>Issues proof solely for this preparation family on the canonical browser-local route.</summary>
    internal static Task TokenAsync(HttpContext http) => IdentityBrowserProof.TokenAsync(http, BrowserMutationPurpose.RolePermissions,
        RolePermissionRequest.ProofAsync, token => new RoleAntiforgeryToken(token), Title);

    /// <summary>Discards submitted selections and upstream bodies when reporting finite management failures.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => Missing,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status412PreconditionFailed or StatusCodes.Status428PreconditionRequired => Stale,
        _ => Unavailable
    };
}

/// <summary>Exposes only a server-constructed issuer continuation and the original bounded decision deadline.</summary>
internal sealed record BrowserRolePermissionPending([property: Url] string ConfirmationUrl, DateTimeOffset ExpiresAt);
