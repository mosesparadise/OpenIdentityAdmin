using IdentityPlatform.AuthServer.Features.Accounts.Passkeys;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IdentityPlatform.AuthServer.Features.Accounts.AdministratorPasskeys;

/// <summary>Restricts administrator passkey changes to a revalidated session with fresh password and app verification.</summary>
/// <example><code>// Select Manage passkey in the administrator Account security page.</code></example>
[Authorize(AuthenticationSchemes = AccountSchemes.Administrator)]
public sealed class ManageAdministratorPasskey : PasskeyPage
{
    internal PasskeyForm? Setup
    {
        get; private set;
    }
    internal bool Changed
    {
        get; private set;
    }
    private AdministratorPasskeyManagement Management => HttpContext.RequestServices.GetRequiredService<AdministratorPasskeyManagement>();

    /// <summary>Offers only the signed-in administrator's current setup options.</summary>
    /// <example><code>// GET /account/administrator/security/passkeys with the named administrator cookie.</code></example>
    public async Task<IActionResult> OnGetAsync()
    {
        if (!Allowed || await AdministratorSecurityBrowser.CandidateAsync(HttpContext) is not { } source ||
            await Management.PrepareAsync(HttpContext, source) is not { } creation)
        {
            return Unauthorized();
        }
        Setup = new(creation.Options, Tickets.SealAdministrator(source.SessionId, creation.State), creation.Registered, true);
        return Page();
    }

    /// <summary>Requires a distinct removal action, or a complete device response, with no submitted owner or redirect.</summary>
    /// <example><code>// Submit the original protected creation form with a current password and an unused authenticator code.</code></example>
    public async Task<IActionResult> OnPostAsync()
    {
        if (!Allowed || await AdministratorSecurityBrowser.CandidateAsync(HttpContext) is not { } source)
        {
            return Unauthorized();
        }
        var form = await AdministratorBrowser.FormAsync(HttpContext, Ticket, Password, Code, Credential);
        var remove = form is null;
        form ??= await AdministratorBrowser.FormAsync(HttpContext, Ticket, Password, Code, Remove);
        if (form is null || (remove && form[Remove][0] != Remove) || form[Password][0]!.Length > AdministratorBrowser.PasswordLength)
        {
            return BadRequest();
        }
        if (Tickets.ReadAdministrator(source.SessionId, form[Ticket][0]) is { } ticket)
        {
            var change = new PasskeyChange(form[Password][0]!, form[Code][0]!, form[Credential].ToString(), remove);
            Changed = await Management.ChangeAsync(HttpContext, source, ticket, change);
        }
        if (Changed)
        {
            await HttpContext.SignOutAsync(AccountSchemes.Administrator);
        }
        else
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        return Page();
    }
}
