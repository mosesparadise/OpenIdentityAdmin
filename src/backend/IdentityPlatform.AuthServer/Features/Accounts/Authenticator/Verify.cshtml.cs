using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Authenticator;

/// <summary>Completes ordinary login only after checking a current password challenge and a fresh app code.</summary>
/// <example><code>// Visit /account/verify after submitting the password form.</code></example>
public sealed class VerifyModel : PageModel
{
    internal bool Failed
    {
        get; private set;
    }

    /// <summary>Redirects missing and expired password challenges to fresh sign-in.</summary>
    /// <example><code>// GET /account/verify</code></example>
    public IActionResult OnGet()
    {
        if (!Request.IsHttps || Request.QueryString.HasValue)
        {
            return BadRequest();
        }
        return HttpContext.RequestServices.GetRequiredService<FactorTickets>().Read(Request.Cookies[FactorTickets.Cookie]) is null
            ? Redirect(SessionBrowser.Login) : Page();
    }

    /// <summary>Issues the account cookie only after atomically consuming the challenge and app code.</summary>
    /// <example><code>// POST the Code and antiforgery fields from the verification form.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        if (form.Files.Count != 0 || form.Keys.Any(key => key is not (SignInModel.Antiforgery or FactorPage.Code)) || form[FactorPage.Code].Count != 1)
        {
            return BadRequest();
        }
        var browser = HttpContext.RequestServices.GetRequiredService<SessionBrowser>();
        var service = HttpContext.RequestServices.GetRequiredService<FactorService>();
        var id = await service.VerifyAsync(Request.Cookies[FactorTickets.Cookie], form[FactorPage.Code].ToString(), browser.Handle(Request), token);
        if (id is null)
        {
            Failed = true;
            return Page();
        }
        FactorTickets.Clear(Response);
        browser.Issue(Response, id);
        return Redirect(SessionBrowser.Home);
    }
}
