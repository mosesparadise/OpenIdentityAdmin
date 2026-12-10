using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Displays the current owner's username only after checking the issuer-side session.</summary>
/// <example><code>// GET /account on the issuer HTTPS origin.</code></example>
public sealed class AccountModel : PageModel
{
    public string? AccountName
    {
        get; private set;
    }

    /// <summary>Rechecks eligibility on every visit and offers fresh sign-in when a previously presented session is unavailable.</summary>
    /// <example><code>// Reload /account after a session expires.</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue)
        {
            return BadRequest();
        }
        if (!Request.Cookies.ContainsKey(SessionBrowser.CookieName))
        {
            return Redirect(SessionBrowser.Login);
        }
        var browser = HttpContext.RequestServices.GetRequiredService<SessionBrowser>();
        var sessions = HttpContext.RequestServices.GetRequiredService<OrdinarySessionService>();
        AccountName = await sessions.GetUsernameAsync(browser.Handle(Request), token);
        return Page();
    }
}
