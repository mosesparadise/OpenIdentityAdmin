using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Registration;

/// <summary>Allows the mailbox holder to supply credentials for a fresh account in a single submission.</summary>
/// <example><code>// GET /account/register/complete</code></example>
public sealed class CompleteModel : PageModel
{
    internal const string Code = "Code", Username = "Username", Password = "Password";
    internal RegistrationResult? Result
    {
        get; private set;
    }

    /// <summary>Leaves all pending work intact on a mail preview or browser navigation.</summary>
    /// <example><code>// GET /account/register/complete over HTTPS.</code></example>
    public IActionResult OnGet() => !Request.IsHttps || Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Rejects duplicate and extra fields without reflecting the submitted values.</summary>
    /// <example><code>// Submit Code, Username and Password using the native issuer form.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        var valid = form.Files.Count == 0 && form.Keys.All(key => key is Code or Username or Password or StartModel.Antiforgery) &&
            form[Code].Count == 1 && form[Username].Count == 1 && form[Password].Count == 1;
        var service = HttpContext.RequestServices.GetRequiredService<RegistrationService>();
        Result = await service.CompleteAsync(valid ? form[Code][0] : null, form[Username].FirstOrDefault(), form[Password].FirstOrDefault(), token);
        return Page();
    }
}
