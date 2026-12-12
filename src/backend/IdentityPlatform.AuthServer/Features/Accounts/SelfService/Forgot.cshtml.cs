using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.AuthServer.Features.Accounts.SelfService;

/// <summary>Accepts a username and existing email address without confirming account or delivery state.</summary>
/// <example><code>// Open /account/forgot-password over HTTPS.</code></example>
public sealed class ForgotModel : PageModel
{
    internal const string Username = "Username", Email = "Email", Antiforgery = "__RequestVerificationToken";
    private const int FailureEvent = 1004;
    private const string Failure = "Self-service reset request could not be processed.";
    private static readonly Action<ILogger, Exception?> ReportFailure = LoggerMessage.Define(LogLevel.Warning, new EventId(FailureEvent), Failure);
    public bool Submitted
    {
        get; private set;
    }

    /// <summary>Serves a blank request form without accepting a continuation or query data.</summary>
    /// <example><code>// GET /account/forgot-password</code></example>
    public IActionResult OnGet() => !Request.IsHttps || Request.QueryString.HasValue ? BadRequest() : Page();

    /// <summary>Displays identical guidance for unknown, unavailable, throttled and admitted submissions.</summary>
    /// <example><code>// Submit Username and Email with the issuer's antiforgery field.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        var service = HttpContext.RequestServices.GetRequiredService<PublicResetService>();
        try
        {
            var admitted = await service.AdmitAsync(completion: false, token);
            if (!Request.IsHttps || Request.QueryString.HasValue || !Request.HasFormContentType)
            {
                return BadRequest();
            }
            var form = await Request.ReadFormAsync(token);
            if (form.Files.Count != 0 || form.Keys.Any(field => field is not (Username or Email or Antiforgery)) ||
                form[Username].Count != 1 || form[Email].Count != 1)
            {
                return BadRequest();
            }
            if (admitted)
            {
                await service.StartAsync(form[Username][0], form[Email][0], token);
            }
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            ReportFailure(HttpContext.RequestServices.GetRequiredService<ILogger<ForgotModel>>(), null);
        }
        Submitted = true;
        return Page();
    }
}
