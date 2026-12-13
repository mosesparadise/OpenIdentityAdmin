using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.Passkeys;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.AuthServer.Features.Accounts.AdministratorPasskeys;

/// <summary>Starts a standalone or application-bound administrator sign-in without trusting any existing cookie as proof.</summary>
/// <example><code>// GET /account/administrator/passkey after choosing the passkey link on the administrator sign-in page.</code></example>
public sealed class AdministratorPasskeyPage : PasskeyPage
{
    internal const string Manage = "/account/administrator/security/passkeys", Login = "/account/administrator/passkey";
    private const string ReferrerPolicy = "Referrer-Policy", FormReferrer = "strict-origin";
    private IServiceProvider Services => HttpContext.RequestServices;
    internal string? Options
    {
        get; private set;
    }
    internal string? Intent
    {
        get; private set;
    }
    internal bool Expired
    {
        get; private set;
    }
    internal string Retry => Intent is null ? Login : QueryHelpers.AddQueryString(Login, BrowserAccountProfile.Intent, Intent);
    internal string Fallback => Intent is null ? AdministratorBrowser.LoginPath :
        QueryHelpers.AddQueryString(BrowserAccountProfile.LoginPath, BrowserAccountProfile.Intent, Intent);

    /// <summary>Requires the original protected entry when the browser supplies an application intent.</summary>
    /// <example><code>// GET /account/administrator/passkey?Intent=opaque-selector from the application login.</code></example>
    public async Task<IActionResult> OnGetAsync()
    {
        if (!Request.IsHttps)
        {
            return BadRequest();
        }
        BrowserEntry? entry = null;
        if (Request.QueryString.HasValue)
        {
            Intent = BrowserAccountRequest.Intent(HttpContext, mfa: false);
            var profile = Services.GetService<BrowserAccountProfile>();
            if (Intent is null || profile is null || (entry = Services.GetRequiredService<BrowserAccountProof>().Read(HttpContext, Intent)) is null)
            {
                return Unavailable();
            }
            Response.Headers[ReferrerPolicy] = FormReferrer;
            AccountRequestGuard.AllowBrowserFormReturn(HttpContext, profile);
        }
        var options = await Services.GetRequiredService<IPasskeyHandler<PlatformUser>>().MakeRequestOptionsAsync(null, HttpContext);
        Tickets.BeginAdministrator(Response, options.AssertionState ?? throw new FactorUnavailableException(), entry?.Request);
        Options = options.RequestOptionsJson;
        return Page();
    }

    /// <summary>Accepts one exact challenge response and issues only after a successful audited transaction.</summary>
    /// <example><code>// POST the signed credential and antiforgery field, preserving the original intent when present.</code></example>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!Allowed || await AdministratorBrowser.FormAsync(HttpContext, Credential) is not { } form)
        {
            return Allowed ? await ApplicationAsync() : BadRequest();
        }
        var ticket = Tickets.FinishAdministrator(HttpContext, null);
        if (ticket is not null && await VerifyAsync(ticket, form, null) is { BrowserCompletion: null } grant)
        {
            await Services.GetRequiredService<AdministratorTicketPermit>().IssueAsync(HttpContext, grant);
            return LocalRedirect(AdministratorBrowser.SecurityPath);
        }
        return Denied();
    }

    /// <summary>Admits only a pending entry for the protected browser, with the fixed return origin and original deadline.</summary>
    private async Task<IActionResult> ApplicationAsync()
    {
        var profile = Services.GetService<BrowserAccountProfile>();
        if (profile is null || await BrowserAccountRequest.FormAsync(HttpContext, profile, BrowserAccountProfile.Intent, Credential) is not { } form ||
            Services.GetRequiredService<BrowserAccountProof>().Read(HttpContext, form[BrowserAccountProfile.Intent][0]!) is not { } entry)
        {
            return Unavailable();
        }
        Intent = entry.Intent;
        if (Tickets.FinishAdministrator(HttpContext, entry.Request) is not { } ticket ||
            !await Services.GetRequiredService<IssuerContinuationService>().AdmitForBrowserAsync(entry.Request!, entry.Expires, HttpContext.RequestAborted))
        {
            return Denied();
        }
        var grant = await VerifyAsync(ticket, form, entry.Request);
        var location = await Services.GetRequiredService<BrowserAccountJourney>().PublishAsync(HttpContext, entry, grant);
        return location is null ? Denied() : Redirect(location);
    }

    /// <summary>Delegates native verification and commit to the dedicated administrator owner.</summary>
    private async Task<JourneyCompletion.Grant?> VerifyAsync(PasskeyTicket ticket, IFormCollection form, IssuerContinuationRequest? entry)
    {
        var grant = await JourneyCompletion.Grant.PasskeyAsync(Services.GetRequiredService<AdministratorPasskeyLogin>(),
            HttpContext, ticket, form[Credential][0]!, entry);
        if (grant is null)
        {
            await Services.GetRequiredService<JourneyDenial>().PasskeyAsync(HttpContext.RequestAborted);
        }
        return grant;
    }

    /// <summary>Offers safe restart guidance without rendering an unverified intent.</summary>
    private PageResult Unavailable()
    {
        Intent = null;
        Expired = true;
        return Denied();
    }

    /// <summary>Reports one failure without revealing credential existence or a usable challenge.</summary>
    private PageResult Denied()
    {
        Response.StatusCode = StatusCodes.Status400BadRequest;
        Failed = true;
        return Page();
    }
}
