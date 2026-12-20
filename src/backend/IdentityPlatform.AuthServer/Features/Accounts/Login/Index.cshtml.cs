using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Pilot;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;

namespace IdentityPlatform.AuthServer.Features.Accounts.Login;

/// <summary>Renders the pilot password form only for an active browser-bound interaction.</summary>
/// <example><code>// GET /account/login with the interaction issued by the application sign-in flow.</code></example>
public sealed class IndexModel(LoginInteractions interactions, IStringLocalizer<AccountText> text) : PageModel
{
    private const string Missing = "Missing", Rejected = "Rejected";

    private const string Completion = "/account/complete?interaction=";

    [BindProperty(SupportsGet = true)]
    public string? Interaction
    {
        get; set;
    }
    [BindProperty]
    public string? Username
    {
        get; set;
    }
    [BindProperty]
    public string? Password
    {
        get; set;
    }
    public bool Unavailable
    {
        get; private set;
    }
    public string? Error
    {
        get; private set;
    }

    /// <summary>Offer the restart view for missing or completed interactions.</summary>
    /// <example><code>// GET /account/login without an interaction returns the restart view.</code></example>
    public async Task OnGetAsync()
    {
        var interaction = await interactions.BoundAsync(HttpContext, Interaction);
        Unavailable = interaction is null || interaction.CompletedSessionId is not null;
        if (Unavailable)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
        }
    }

    /// <summary>Remove submitted password state before validation and sign in only for a completed interaction.</summary>
    /// <example><code>// POST the original pilot form with its interaction and antiforgery fields.</code></example>
    public async Task<IActionResult> OnPostAsync()
    {
        var password = Password ?? string.Empty;
        Password = null;
        ModelState.Remove(nameof(Password));
        var interaction = await interactions.BoundAsync(HttpContext, Interaction);
        if (interaction is null || interaction.CompletedSessionId is not null)
        {
            Unavailable = true;
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }
        if (string.IsNullOrEmpty(Username) || string.IsNullOrEmpty(password))
        {
            Error = text[Missing].Value;
            return Page();
        }
        var previous = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var session = await interactions.CompleteAsync(interaction, Username, password,
            previous.Principal?.FindFirstValue(PilotProfile.SessionClaim), HttpContext.RequestAborted);
        if (session is null)
        {
            Error = text[Rejected].Value;
            return Page();
        }
        HttpContext.RequestAborted.ThrowIfCancellationRequested();
        var identity = new ClaimsIdentity(IdentityConstants.ApplicationScheme);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, session.UserId));
        identity.AddClaim(new Claim(PilotProfile.SessionClaim, session.Id));
        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, new ClaimsPrincipal(identity),
            new AuthenticationProperties
            {
                IsPersistent = false,
                AllowRefresh = false,
                IssuedUtc = DateTimeOffset.FromUnixTimeSeconds(session.AuthenticatedAt),
                ExpiresUtc = DateTimeOffset.FromUnixTimeSeconds(session.ExpiresAt)
            });
        return LocalRedirect(Completion + interaction.Id);
    }
}
