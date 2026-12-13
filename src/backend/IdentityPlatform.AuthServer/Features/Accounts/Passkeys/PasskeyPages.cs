using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Restricts passkey forms to the fixed HTTPS issuer pages and their own field sets.</summary>
/// <example><code>// GET /account/passkey starts a discoverable sign-in.</code></example>
public abstract class PasskeyPage : PageModel
{
    internal const string Ticket = "Ticket", Credential = "Credential", Password = "Password", Code = "Code", Remove = "Remove";
    internal bool Failed
    {
        get; set;
    }
    internal bool Allowed => Request.IsHttps && !Request.QueryString.HasValue;
    internal PasskeyTickets Tickets => HttpContext.RequestServices.GetRequiredService<PasskeyTickets>();
    internal SessionBrowser Browser => HttpContext.RequestServices.GetRequiredService<SessionBrowser>();

    /// <summary>Rejects duplicate, extra, missing or file fields including any client-provided target or user identifier.</summary>
    internal static bool Valid(IFormCollection form, params string[] fields) =>
        form.Files.Count == 0 && form.Count == fields.Length + 1 && form[SignInModel.Antiforgery].Count == 1 &&
        fields.All(field => form[field].Count == 1 && !string.IsNullOrEmpty(form[field][0]));
}

/// <summary>Issues a fresh protected anonymous challenge without looking up or advertising any owner.</summary>
/// <example><code>// Choose the passkey link on /account/sign-in.</code></example>
public sealed class PasskeyLoginModel : PasskeyPage
{
    internal string? Options
    {
        get; private set;
    }

    /// <summary>Offers the device's own discoverable credentials for the configured relying party.</summary>
    /// <example><code>// GET /account/passkey</code></example>
    public async Task<IActionResult> OnGetAsync()
    {
        if (!Allowed)
        {
            return BadRequest();
        }
        var handler = HttpContext.RequestServices.GetRequiredService<IPasskeyHandler<PlatformUser>>();
        var options = await handler.MakeRequestOptionsAsync(null, HttpContext);
        Tickets.Issue(Response, options.AssertionState ?? throw new FactorUnavailableException());
        Options = options.RequestOptionsJson;
        return Page();
    }

    /// <summary>Allows only the pending browser ceremony to open a new ordinary session.</summary>
    /// <example><code>// POST the device response and antiforgery field to /account/passkey.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Allowed || !Request.HasFormContentType || !Valid(await Request.ReadFormAsync(token), Credential))
        {
            return BadRequest();
        }
        var ticket = Tickets.Assertion(Request);
        Response.Cookies.Delete(PasskeyTickets.Cookie, SessionBrowser.Options());
        var handle = ticket is null ? null : await HttpContext.RequestServices.GetRequiredService<PasskeyAdmission>()
            .VerifyAsync(HttpContext, ticket, Request.Form[Credential].ToString(), Browser.Handle(Request), token);
        if (handle is null)
        {
            Failed = true;
            return Page();
        }
        FactorTickets.Clear(Response);
        Browser.Issue(Response, handle);
        return Redirect(SessionBrowser.Home);
    }
}

/// <summary>Requires a live ordinary two-step session for the complete passkey lifecycle.</summary>
/// <example><code>// Open /account/passkeys from account settings.</code></example>
public sealed class ManagePasskeyModel : PasskeyPage
{
    internal PasskeyForm? Setup
    {
        get; private set;
    }
    internal bool Changed
    {
        get; private set;
    }
    private PasskeyManagement Management => HttpContext.RequestServices.GetRequiredService<PasskeyManagement>();

    /// <summary>Offers creation or replacement for the current eligible owner.</summary>
    /// <example><code>// GET /account/passkeys</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!Allowed)
        {
            return BadRequest();
        }
        Setup = await Management.PrepareAsync(HttpContext, Browser.Handle(Request), token);
        return Setup is null ? Redirect(SessionBrowser.Home) : Page();
    }

    /// <summary>Distinguishes explicit removal from a verified creation response. A missing credential never implies removal.</summary>
    /// <example><code>// POST the reviewed form to /account/passkeys.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Allowed || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        var remove = form[Remove].ToString() == Remove;
        if (!Valid(form, Ticket, Password, Code, remove ? Remove : Credential))
        {
            return BadRequest();
        }
        var handle = Browser.Handle(Request);
        var ticket = handle is null ? null : Tickets.Read(handle, form[Ticket].ToString());
        if (ticket is not null)
        {
            var change = new PasskeyChange(form[Password].ToString(), form[Code].ToString(), form[Credential].ToString(), remove);
            Changed = await Management.ChangeAsync(HttpContext, handle!, ticket, change, token) is not null;
        }
        if (Changed)
        {
            SessionBrowser.Clear(Response);
            FactorTickets.Clear(Response);
        }
        Failed = !Changed;
        return Page();
    }
}
