using System.Data.Common;
using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.RolePermissions;

/// <summary>Shows and consumes only an API-admitted role change under its original native issuer session.</summary>
/// <example><code>// Open the issuer link from Roles, review the stored change and submit the native form.</code></example>
public sealed class ConfirmModel(IServiceProvider services) : PageModel
{
    private const string ReferrerHeader = "Referrer-Policy";
    private const string OriginReferrer = "strict-origin";
    private BrowserAccountProfile Profile => services.GetRequiredService<BrowserAccountProfile>();
    private RolePermissionConfirmation Confirmation => services.GetRequiredService<RolePermissionConfirmation>();
    private RolePermissionReview Receipt => services.GetRequiredService<RolePermissionReview>();
    internal string ReturnUrl => Profile.Roles.AbsoluteUri;
    internal string? Handle
    {
        get; private set;
    }
    internal string? Review
    {
        get; private set;
    }
    internal RolePermissionSelection? Selection
    {
        get; private set;
    }
    internal RolePermissionResult Result
    {
        get; private set;
    }

    /// <summary>Rechecks the original source authority before displaying the stored selection and issuing its session-bound form.</summary>
    /// <example><code>// GET /account/administrator/roles/permissions/confirm?Intent=0123456789abcdef0123456789abcdef</code></example>
    public async Task<IActionResult> OnGetAsync()
    {
        var handle = await RolePermissionRequest.ReadAsync(HttpContext);
        if (handle is null)
        {
            return Finish(StatusCodes.Status400BadRequest);
        }
        var candidate = await AdministratorSecurityBrowser.CandidateAsync(HttpContext);
        if (candidate is null)
        {
            return Finish(StatusCodes.Status401Unauthorized);
        }
        try
        {
            var selection = await Confirmation.ReadAsync(handle, candidate, HttpContext.RequestAborted);
            if (selection is null || services.GetRequiredService<TimeProvider>().GetUtcNow().ToUnixTimeSeconds() >= selection.ExpiresAt)
            {
                return Finish(StatusCodes.Status404NotFound);
            }
            Selection = selection;
            Handle = handle;
            Review = Receipt.Issue(handle, candidate);
            Response.Headers[ReferrerHeader] = OriginReferrer;
            return Page();
        }
        catch (Exception error) when (Unavailable(error))
        {
            return Finish(StatusCodes.Status503ServiceUnavailable, RolePermissionResult.Uncertain);
        }
    }

    /// <summary>Checks the rendered form and native session before dispatching a single cancellation or atomic credential-backed command.</summary>
    /// <example><code>// Submit the issuer-rendered confirm or cancel form, then follow its fixed Roles link for current state.</code></example>
    public async Task<IActionResult> OnPostAsync()
    {
        var form = await RolePermissionRequest.FormAsync(HttpContext, Profile);
        if (form is null)
        {
            return Finish(StatusCodes.Status400BadRequest);
        }
        var candidate = await AdministratorSecurityBrowser.CandidateAsync(HttpContext);
        if (candidate is null)
        {
            return Finish(StatusCodes.Status401Unauthorized);
        }
        if (!Receipt.Matches(form.Review, form.Handle, candidate))
        {
            return Finish(StatusCodes.Status400BadRequest);
        }
        try
        {
            if (form.Password is null)
            {
                return await Confirmation.CancelAsync(form.Handle, candidate, HttpContext.RequestAborted)
                    ? Finish(StatusCodes.Status200OK, RolePermissionResult.Cancelled) : Finish(StatusCodes.Status403Forbidden);
            }
            var outcome = await Confirmation.ExecuteAsync(form.Handle, candidate, form.Password, form.Code!, HttpContext.RequestAborted);
            return outcome switch
            {
                GovernanceOutcome.Accepted => Finish(StatusCodes.Status200OK, RolePermissionResult.Confirmed),
                GovernanceOutcome.NoChange => Finish(StatusCodes.Status200OK, RolePermissionResult.Unchanged),
                _ => Finish(StatusCodes.Status403Forbidden)
            };
        }
        catch (Exception error) when (Unavailable(error))
        {
            return Finish(StatusCodes.Status503ServiceUnavailable, RolePermissionResult.Uncertain);
        }
    }

    /// <summary>Classifies uncertain provider or ceremony failures without exposing operational details or inviting an automatic retry.</summary>
    private bool Unavailable(Exception error) => error is GovernanceUnavailableException or FactorUnavailableException or DbException or DbUpdateException or TimeoutException ||
        error is OperationCanceledException && !HttpContext.RequestAborted.IsCancellationRequested;

    /// <summary>Renders a bounded outcome without redisplaying credentials, selectors or an unverified grant state.</summary>
    private PageResult Finish(int status, RolePermissionResult result = RolePermissionResult.Denied)
    {
        Response.StatusCode = status;
        Result = result;
        return Page();
    }
}

/// <summary>Limits issuer outcome text to the current request; the Roles workspace performs its own fresh authorized read.</summary>
internal enum RolePermissionResult
{
    Pending, Denied, Confirmed, Cancelled, Unchanged, Uncertain
}
