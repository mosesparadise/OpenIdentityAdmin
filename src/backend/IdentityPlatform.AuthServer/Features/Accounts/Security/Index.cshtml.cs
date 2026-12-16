using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Security;

/// <summary>Displays only the authenticated account's current session status.</summary>
/// <example><code>// GET /account/administrator/security with a committed administrator cookie.</code></example>
[Authorize(AuthenticationSchemes = AccountSchemes.Administrator)]
public sealed class IndexModel : PageModel
{
    internal PersonalAccess[] Access { get; private set; } = [];
    private const string Family = "Family";
    internal bool Passkey
    {
        get; private set;
    }
    public DateTimeOffset PasswordVerifiedAt
    {
        get; private set;
    }
    public DateTimeOffset FactorVerifiedAt
    {
        get; private set;
    }
    public DateTimeOffset ExpiresAt
    {
        get; private set;
    }

    /// <summary>Uses this request's authoritative validation result rather than browser claims for authentication times.</summary>
    /// <example><code>// GET /account/administrator/security; render only this feature’s permitted account view.</code></example>
    public async Task<IActionResult> OnGetAsync()
    {
        if (Request.Query.Count != 0 || HttpContext.Items[AdministratorCookieEvents.StatusKey] is not JourneySession status)
        {
            return Unauthorized();
        }
        Passkey = status.Passkey;
        PasswordVerifiedAt = DateTimeOffset.FromUnixTimeSeconds(status.PasswordVerifiedAt);
        FactorVerifiedAt = DateTimeOffset.FromUnixTimeSeconds(status.FactorVerifiedAt);
        ExpiresAt = DateTimeOffset.FromUnixTimeSeconds(status.ExpiresAt);
        if (HttpContext.RequestServices.GetService<Protocol.Hosting.ProtocolProfiles>()?.Managed == true)
        {
            Access = await PersonalAccess.RunAsync(HttpContext, status, null);
        }
        return Page();
    }

    /// <summary>Withdraw just the selected decision after native antiforgery and current administrator session validation.</summary>
    /// <example><code>// Submit the rendered Family and antiforgery fields to /account/administrator/security.</code></example>
    public async Task<IActionResult> OnPostAsync()
    {
        if (HttpContext.RequestServices.GetService<Protocol.Hosting.ProtocolProfiles>()?.Managed != true ||
            HttpContext.Items[AdministratorCookieEvents.StatusKey] is not JourneySession session ||
            await AdministratorBrowser.FormAsync(HttpContext, Family) is not { } form || !ManagedLoginRules.IsSecret(form[Family][0]))
        {
            return BadRequest();
        }
        await PersonalAccess.RunAsync(HttpContext, session, form[Family][0]);
        return LocalRedirect(AdministratorBrowser.SecurityPath);
    }
}
