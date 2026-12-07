using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinaryRecovery;

/// <summary>Accepts private form data once without placing a submitted credential or password into rendered model state.</summary>
/// <example><code>// POST a mailbox code to the fixed issuer route over HTTPS with its antiforgery token.</code></example>
public abstract class RecoveryPage(bool confirmAddress) : PageModel
{
    private const string Code = "code", Password = "password", Antiforgery = "__RequestVerificationToken";
    private const int MaximumPassword = 256;
    public bool Completed
    {
        get; private set;
    }
    public bool Attempted
    {
        get; private set;
    }

    /// <summary>Displays a blank form without inspecting or consuming any recovery proof.</summary>
    /// <example><code>// GET /account/recovery/reset</code></example>
    public IActionResult OnGet() => Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Accepts exactly one code and, for password recovery, one owner-selected new password.</summary>
    /// <example><code>// Submit with form encoding and native antiforgery protection.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        Attempted = true;
        var form = await Request.ReadFormAsync(cancellationToken);
        if (form.Files.Count != 0 || form.Keys.Any(field => field != Antiforgery && field != Code && (confirmAddress || field != Password)) ||
            form[Code].Count != 1 || !confirmAddress && form[Password].Count != 1)
        {
            return Page();
        }
        var password = confirmAddress ? null : form[Password][0];
        if (confirmAddress || password is { Length: > 0 and <= MaximumPassword })
        {
            var redemption = HttpContext.RequestServices.GetRequiredService<RecoveryRedemption>();
            Completed = await redemption.CompleteAsync(form[Code][0]!, password, cancellationToken);
        }
        return Page();
    }
}

/// <summary>Accepts the native single-use ordinary account password reset.</summary>
/// <example><code>// GET /account/recovery/reset</code></example>
public sealed class ResetModel() : RecoveryPage(confirmAddress: false);

/// <summary>Accepts the mailbox proof for an address previously submitted with independent account-owner verification.</summary>
/// <example><code>// GET /account/recovery/confirm-address</code></example>
public sealed class ConfirmModel() : RecoveryPage(confirmAddress: true);
