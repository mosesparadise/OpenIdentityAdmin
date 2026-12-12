using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Verifies a single password form and issues an independent, server-revocable browser session.</summary>
/// <example><code>// Open /account/sign-in and submit the issuer-rendered form.</code></example>
public sealed class SignInModel : PageModel
{
    internal const string Username = "Username", Password = "Password", Antiforgery = "__RequestVerificationToken";
    internal const int MaximumPassword = 256;
    public bool Attempted
    {
        get; private set;
    }

    /// <summary>Offers sign-in only at the fixed destination.</summary>
    /// <example><code>// GET /account/sign-in</code></example>
    public IActionResult OnGet() => !Request.IsHttps || Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Uses native password verification and sends the opaque credential only after admission commits.</summary>
    /// <example><code>// POST the username, password and antiforgery field to /account/sign-in.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        if (form.Files.Count != 0 || form.Keys.Any(key => key is not (Antiforgery or Username or Password)))
        {
            return BadRequest();
        }
        Attempted = true;
        if (form[Username].Count != 1 || form[Password].Count != 1 ||
            form[Username][0] is not { Length: > 0 and <= UserDirectoryRules.UserNameLength } name ||
            form[Password][0] is not { Length: > 0 and <= MaximumPassword } password)
        {
            return Page();
        }
        var browser = HttpContext.RequestServices.GetRequiredService<SessionBrowser>();
        var sessions = HttpContext.RequestServices.GetRequiredService<OrdinarySessionService>();
        var result = await sessions.BeginAsync(name, password, browser.Handle(Request), token);
        if (result?.Challenge is { } challenge)
        {
            FactorTickets.Issue(Response, challenge);
            return Redirect(FactorTickets.Verify);
        }
        if (result?.Session?.Id is not { } handle)
        {
            return Page();
        }
        if (Request.Cookies.ContainsKey(FactorTickets.Cookie))
        {
            FactorTickets.Clear(Response);
        }
        browser.Issue(Response, handle);
        return Redirect(SessionBrowser.Home);
    }
}
