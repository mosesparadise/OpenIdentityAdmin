using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Authenticator;

/// <summary>Shares purpose-bound authenticator forms without accepting an owner, destination or mode from form fields.</summary>
/// <example><code>// Visit /account/authenticator from a current ordinary session.</code></example>
public abstract class FactorPage : PageModel
{
    internal const string Ticket = "Ticket", Proof = "Proof", Code = "Code", Password = "Password";
    internal abstract string Path
    {
        get;
    }
    internal bool Recovery => Path == FactorTickets.Recover;
    internal bool Regenerate => Path == FactorTickets.Codes;
    internal bool Enrolled
    {
        get; private set;
    }
    internal bool Failed
    {
        get; private set;
    }
    internal string? Seed
    {
        get; private set;
    }
    internal string? FormTicket
    {
        get; private set;
    }
    internal string[]? Codes
    {
        get; private set;
    }
    private FactorTickets Tickets => HttpContext.RequestServices.GetRequiredService<FactorTickets>();
    private SessionBrowser Browser => HttpContext.RequestServices.GetRequiredService<SessionBrowser>();

    /// <summary>Issues a protected five-minute setup form without installing anything on the account.</summary>
    /// <example><code>// GET /account/authenticator or /account/recovery-codes</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue)
        {
            return BadRequest();
        }
        var binding = await BindingAsync(token);
        if (binding is null)
        {
            return Redirect(SessionBrowser.Login);
        }
        Seed = Regenerate ? string.Empty : HttpContext.RequestServices.GetRequiredService<UserManager<PlatformUser>>().GenerateNewAuthenticatorKey();
        FormTicket = Tickets.Seal(Path + binding, Seed);
        return Page();
    }

    /// <summary>Only returns a new code list after native factor verification, revocation and audit have committed.</summary>
    /// <example><code>// Submit the issuer form once and save the returned recovery codes offline.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var binding = await BindingAsync(token);
        var form = await Request.ReadFormAsync(token);
        if (!Valid(form))
        {
            return BadRequest();
        }
        var key = binding is null ? null : Tickets.Unseal(Path + binding, form[Ticket][0]);
        if (key is not null && Tickets.Current(key.Issued))
        {
            var change = new FactorChange(key, form[Password].ToString(), form[Proof].ToString(), form[Code].ToString(), Regenerate);
            Codes = await HttpContext.RequestServices.GetRequiredService<FactorService>().ChangeAsync(
                Recovery ? null : binding, Recovery ? Tickets.Read(Request.Cookies[FactorTickets.Cookie]) : null, change, token);
            if (Codes is not null)
            {
                if (!Recovery)
                {
                    SessionBrowser.Clear(Response);
                }
                FactorTickets.Clear(Response);
            }
            else if (!Recovery && binding == await BindingAsync(token) && Tickets.Current(key.Issued))
            {
                Seed = key.Seed;
                FormTicket = form[Ticket][0];
            }
        }
        Failed = Codes is null;
        return Page();
    }

    /// <summary>Uses a different credential for lost-device recovery and ordinary session maintenance.</summary>
    private async Task<string?> BindingAsync(CancellationToken token)
    {
        if (Recovery)
        {
            Enrolled = true;
            return Tickets.Read(Request.Cookies[FactorTickets.Cookie])?.Id.ToString();
        }
        var handle = Browser.Handle(Request);
        var session = await HttpContext.RequestServices.GetRequiredService<OrdinarySessionService>().CurrentAsync(handle, token);
        Enrolled = session?.Enrolled == true;
        return session is null || Regenerate && !Enrolled ? null : handle;
    }

    /// <summary>Rejects extra and duplicate values and prevents a weaker form from selecting a stronger purpose.</summary>
    private bool Valid(IFormCollection form) => form.Files.Count == 0 &&
        form.Keys.All(field => field is Ticket or Proof or Password or Code or SignInModel.Antiforgery) &&
        form[Ticket].Count == 1 && form[Password].Count == (Recovery ? 0 : 1) &&
        form[Proof].Count == (Enrolled ? 1 : 0) && form[Code].Count == (Regenerate ? 0 : 1);
}

/// <summary>Enrolls the first app or replaces an existing app with fresh owner proof.</summary>
/// <example><code>// GET /account/authenticator</code></example>
public sealed class ManageModel : FactorPage
{
    internal override string Path => FactorTickets.Manage;
}

/// <summary>Replaces a lost app using password proof and a single recovery code without issuing a session.</summary>
/// <example><code>// GET /account/recover-authenticator</code></example>
public sealed class RecoverModel : FactorPage
{
    internal override string Path => FactorTickets.Recover;
}

/// <summary>Replaces only recovery codes while retaining the verified app.</summary>
/// <example><code>// GET /account/recovery-codes</code></example>
public sealed class CodesModel : FactorPage
{
    internal override string Path => FactorTickets.Codes;
}
