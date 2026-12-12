using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.SelfService;

/// <summary>Consumes only a self-service proof, with a separate sign-in after successful completion.</summary>
/// <example><code>// Visit /account/reset-password using the fixed address in the message.</code></example>
public sealed class ChangeModel : PageModel
{
    internal const string Code = "Code", Password = "Password";
    public bool? Changed
    {
        get; private set;
    }

    /// <summary>Displays a blank form without consuming proof or mutating an account.</summary>
    /// <example><code>// GET /account/reset-password</code></example>
    public IActionResult OnGet() => !Request.IsHttps || Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Rejects extra fields without reflecting any submitted credentials.</summary>
    /// <example><code>// Submit Code and Password with the native form's antiforgery field.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        var service = HttpContext.RequestServices.GetRequiredService<PublicResetService>();
        var admitted = await service.AdmitAsync(completion: true, token);
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        var valid = form.Files.Count == 0 && form.Keys.All(field => field is Code or Password or ForgotModel.Antiforgery) &&
            form[Code].Count == 1 && form[Password].Count == 1;
        Changed = admitted && valid && await service.FinishAsync(form[Code][0], form[Password][0], token);
        return Page();
    }
}
