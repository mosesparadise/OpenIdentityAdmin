using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.Registration;

/// <summary>Collects the intended recipient without selecting any credentials or confirming eligibility.</summary>
/// <example><code>// GET /account/register</code></example>
public sealed class StartModel : PageModel
{
    private const int RequestFailure = 1003;
    private const string FailureMessage = "Registration request could not be processed.";
    private static readonly Action<ILogger, Exception?> ReportFailure =
        LoggerMessage.Define(LogLevel.Warning, new EventId(RequestFailure), FailureMessage);
    internal const string Email = "Email", Antiforgery = "__RequestVerificationToken";
    public bool Attempted
    {
        get; private set;
    }
    public bool Accepted
    {
        get; private set;
    }

    /// <summary>Rejects caller-selected continuations and displays an empty address form.</summary>
    /// <example><code>// GET /account/register over HTTPS.</code></example>
    public IActionResult OnGet() => !Request.IsHttps || Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Returns one acknowledgement for all syntactically valid single recipients.</summary>
    /// <example><code>// Submit Email with the issuer form's anti-forgery field.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        var valid = form.Files.Count == 0 && form.Keys.All(key => key is Email or Antiforgery) && form[Email].Count == 1;
        var address = valid ? form[Email][0] : null;
        var service = HttpContext.RequestServices.GetRequiredService<RegistrationService>();
        try
        {
            await service.RequestAsync(address, token);
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // A write failure must not distinguish eligible recipients from suppressed requests.
            ReportFailure(HttpContext.RequestServices.GetRequiredService<ILogger<StartModel>>(), null);
        }
        Attempted = true;
        Accepted = !string.IsNullOrEmpty(address) && UserProfileRules.IsEmail(address);
        return Page();
    }
}
