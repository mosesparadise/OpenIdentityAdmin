using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinaryRecovery;

/// <summary>Accepts an existing ordinary credential for the account page without issuing a reusable authentication ticket.</summary>
/// <example><code>// Visit /account/recovery/account using the issuer HTTPS origin.</code></example>
public sealed class OwnerModel : PageModel
{
    private const string Name = "username", Password = "password", Email = "email", Csrf = "__RequestVerificationToken";
    private const int MaxPassword = 256;
    public bool Verified
    {
        get; private set;
    }
    public bool Attempted
    {
        get; private set;
    }
    public bool Requested
    {
        get; private set;
    }

    /// <summary>Opens an empty page on the issuer's fixed account-only route.</summary>
    /// <example><code>// GET /account/recovery/account</code></example>
    public IActionResult OnGet() => Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Checks a single explicit form and renders a credential-free result for this request.</summary>
    /// <example><code>// Submit the same-origin form with its antiforgery token.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        Attempted = true;
        var form = await Request.ReadFormAsync(token);
        if (form.Files.Count != 0 || form.Keys.Any(field => field is not (Name or Password or Email or Csrf)) ||
            form[Name].Count != 1 || form[Password].Count != 1 || form[Email].Count > 1 ||
            form[Name][0] is not { Length: > 0 and <= UserDirectoryRules.UserNameLength } name || form[Password][0] is not { Length: > 0 and <= MaxPassword } password)
        {
            return Page();
        }
        var email = form[Email].ToString();
        if (email.Length <= UserProfileRules.EmailLength)
        {
            Requested = email.Length > 0;
            Verified = await HttpContext.RequestServices.GetRequiredService<OwnerVerification>().CheckAsync(name, password, Requested ? email : null, token);
        }
        return Page();
    }
}
