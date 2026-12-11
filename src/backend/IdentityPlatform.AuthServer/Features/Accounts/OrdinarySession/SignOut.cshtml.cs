using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Reviews and ends only the session held by this browser.</summary>
/// <example><code>// Visit /account/sign-out, review its scope, then confirm or cancel.</code></example>
public sealed class SignOutModel : PageModel
{
    public string? Confirmation
    {
        get; private set;
    }

    /// <summary>Shows a non-mutating confirmation bound to the current authenticated session.</summary>
    /// <example><code>// GET /account/sign-out</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue)
        {
            return BadRequest();
        }
        var browser = HttpContext.RequestServices.GetRequiredService<SessionBrowser>();
        var handle = browser.Handle(Request);
        var sessions = HttpContext.RequestServices.GetRequiredService<OrdinarySessionService>();
        if (handle is null || await sessions.GetUsernameAsync(handle, token) is null)
        {
            return Redirect(SessionBrowser.Login);
        }
        Confirmation = browser.Review(handle);
        return Page();
    }

    /// <summary>Commits sign-out before clearing the cookie and rejects a confirmation made for a replaced session.</summary>
    /// <example><code>// POST the reviewed confirmation and antiforgery value to /account/sign-out.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        var browser = HttpContext.RequestServices.GetRequiredService<SessionBrowser>();
        var handle = browser.Handle(Request);
        if (form.Files.Count != 0 || form.Keys.Any(key => key is not (SignInModel.Antiforgery or SessionBrowser.Confirmation)) ||
            form[SessionBrowser.Confirmation].Count != 1 || handle is null || !browser.Matches(handle, form[SessionBrowser.Confirmation][0]))
        {
            return BadRequest();
        }
        var sessions = HttpContext.RequestServices.GetRequiredService<OrdinarySessionService>();
        if (!await sessions.SignOutAsync(handle, token))
        {
            return BadRequest();
        }
        SessionBrowser.Clear(Response);
        return Page();
    }
}
