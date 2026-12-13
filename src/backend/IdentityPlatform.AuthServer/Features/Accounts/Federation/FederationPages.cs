using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OpenIddict.Client.AspNetCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Carries only a locally protected, purpose-specific confirmation through the same-origin form.</summary>
internal sealed record Review(string? Session, string? Identity, AppChallenge? Challenge, long Issued, long Deadline, string Browser)
{
    internal const string Intent = "external.intent", Login = "login", Field = "Review", Code = "Code", Begin = "Begin";
    internal const string Scheme = OpenIddictClientAspNetCoreDefaults.AuthenticationScheme;
    internal const string Cookie = "__Host-external-review";
}

/// <summary>Separates pending external proof from the account, password and recovery schemes.</summary>
internal sealed class ReviewProtection(IDataProtectionProvider ring, FederationProfile profile, TimeProvider clock)
{
    private readonly IDataProtector protector = ring.CreateProtector("IdentityPlatform.ExternalReview.v1", profile.Local.AbsoluteUri, profile.ReviewBinding);

    /// <summary>Seals the original login or session binding without retaining provider tokens or claims.</summary>
    internal string Seal(HttpResponse response, string? session, FederationIdentity? identity, AppChallenge? challenge = null)
    {
        const int EnvelopeCharacters = 1024;
        var issued = clock.GetUtcNow().ToUnixTimeSeconds();
        var binding = Guid.NewGuid().ToString();
        var deadline = Math.Min(issued + FactorTickets.Lifetime, identity?.Deadline ?? long.MaxValue);
        var options = SessionBrowser.Options();
        options.MaxAge = FederationProfile.Lifetime;
        response.Cookies.Append(Review.Cookie, binding, options);
        return protector.Protect(JsonSerializer.Serialize(new Review(session, identity?.Key, challenge, issued, deadline, binding)).PadRight(EnvelopeCharacters));
    }

    /// <summary>Enforces a bounded review interval without extending the original browser or app proof.</summary>
    internal Review? Open(string ticket, string? binding)
    {
        try
        {
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var review = JsonSerializer.Deserialize<Review>(protector.Unprotect(ticket));
            return review is not null && review.Browser == binding && now >= review.Issued && now < review.Deadline ? review : null;
        }
        catch (Exception error) when (error is CryptographicException or JsonException)
        {
            return null;
        }
    }
}

/// <summary>Starts external authentication and accepts only intentional, issuer-rendered confirmation forms.</summary>
/// <example><code>// GET /account/external from the ordinary sign-in page or account settings.</code></example>
public sealed class StartModel : PageModel
{
    internal bool Linking
    {
        get; private set;
    }
    internal string? Ticket
    {
        get; private set;
    }
    internal bool Failed
    {
        get; private set;
    }
    internal bool Changed
    {
        get; private set;
    }
    internal string Provider => Service<FederationProfile>().Issuer.Host;

    /// <summary>Offers removal without contacting the provider. Only a password-free departure page permits the configured redirect.</summary>
    /// <example><code>// Use the link on /account after enrolling an authenticator.</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        var browser = Service<SessionBrowser>();
        var handle = browser.Handle(Request);
        Linking = Request.QueryString.Value == FederationProfile.Management;
        var state = Linking ? await Service<FederationAccounts>().ReadAsync(handle, token) : null;
        if (Linking && state is null)
        {
            return Redirect(SessionBrowser.Home);
        }
        if (state?.Linked == true)
        {
            Ticket = Service<ReviewProtection>().Seal(Response, browser.Review(handle!), null);
        }
        else
        {
            AccountRequestGuard.SetFormDestination(HttpContext, Service<FederationProfile>().Authorization);
        }
        return Page();
    }

    /// <summary>Accepts exactly one bounded start or confirmation with native antiforgery validation.</summary>
    /// <example><code>// Submit the displayed form unchanged, including its antiforgery field.</code></example>
    public async Task<IActionResult> OnPostAsync(CancellationToken token)
    {
        if (!Request.HasFormContentType)
        {
            return BadRequest();
        }
        var form = await Request.ReadFormAsync(token);
        if (form.Files.Count != 0 || form.Any(pair => pair.Value.Count != 1) || !form.ContainsKey(SignInModel.Antiforgery))
        {
            return BadRequest();
        }
        var browser = Service<SessionBrowser>();
        var handle = browser.Handle(Request);
        const int DepartureFields = 2;
        if (form.Count == DepartureFields && form.ContainsKey(Review.Begin))
        {
            return await BeginAsync(form[Review.Begin].ToString(), handle, token);
        }
        if (form.Keys.Any(key => key is not (Review.Field or Review.Code or SignInModel.Password or SignInModel.Antiforgery)) ||
            form[Review.Field].ToString() is not { Length: > 0 and <= AccountPolicy.FormValueLength } value ||
            !form.ContainsKey(Review.Code))
        {
            return BadRequest();
        }
        if (Service<ReviewProtection>().Open(value, Request.Cookies[Review.Cookie]) is not { } review)
        {
            Failed = true;
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return Page();
        }
        return await ConfirmAsync(form, review, handle, token);
    }

    /// <summary>Derives link intent from an existing enrolled session and binds it into one-use native client state.</summary>
    private async Task<IActionResult> BeginAsync(string choice, string? handle, CancellationToken token)
    {
        var state = choice == Review.Begin ? await Service<FederationAccounts>().ReadAsync(handle, token) : null;
        if (state?.Linked == true || choice != (state is null ? Review.Login : Review.Begin) ||
            !await FederationBoundary.CapacityAsync(Service<PlatformDbContext>(), token))
        {
            return BadRequest();
        }
        var properties = new AuthenticationProperties();
        properties.Items[Review.Intent] = state is null ? Review.Login : Service<SessionBrowser>().Review(handle!);
        properties.Items[OpenIddictClientAspNetCoreConstants.Properties.RegistrationId] = FederationProfile.Registration;
        return Challenge(properties, Review.Scheme);
    }

    /// <summary>Requires the original strict session for mutation. A sign-in continuation has no authority over local credentials.</summary>
    private async Task<IActionResult> ConfirmAsync(IFormCollection form, Review review, string? handle, CancellationToken token)
    {
        var accounts = Service<FederationAccounts>();
        var browser = Service<SessionBrowser>();
        var code = form[Review.Code].ToString();
        if (review.Session is not null && handle is not null && browser.Matches(handle, review.Session) &&
            await accounts.ChangeAsync(handle, review.Identity, form[SignInModel.Password].ToString(), code, review.Deadline, token) is not null)
        {
            SessionBrowser.Clear(Response);
            Changed = true;
        }
        else if (review.Session is null && review.Identity is not null && review.Challenge is not null &&
            await accounts.CompleteAsync(review.Challenge, review.Identity, review.Deadline, code, handle, token) is { } session)
        {
            browser.Issue(Response, session);
            return Redirect(SessionBrowser.Home);
        }
        else
        {
            Failed = true;
        }
        return Page();
    }

    /// <summary>Resolves the feature's internal services only for an enabled page.</summary>
    private T Service<T>() where T : notnull => HttpContext.RequestServices.GetRequiredService<T>();
}

/// <summary>Renders local confirmation after the validated cross-site callback, without relying on a cross-site session cookie.</summary>
/// <example><code>// The configured provider returns a code to /account/external/callback.</code></example>
public sealed class CallbackModel : PageModel
{
    internal bool Linking
    {
        get; private set;
    }
    internal string? Ticket
    {
        get; private set;
    }
    internal string Provider => HttpContext.RequestServices.GetRequiredService<FederationProfile>().Issuer.Host;

    /// <summary>Issues neither a session nor a link on GET. The second factor is verified on a separate local POST.</summary>
    /// <example><code>// Complete the provider prompt in the browser that started the request.</code></example>
    public async Task<IActionResult> OnGetAsync(CancellationToken token)
    {
        var result = await HttpContext.AuthenticateAsync(Review.Scheme);
        if (result.Succeeded && result.Properties?.Items.TryGetValue(Review.Intent, out var intent) == true &&
            !string.IsNullOrEmpty(intent) && HttpContext.Features.Get<FederationIdentity>() is { } identity)
        {
            Linking = intent != Review.Login;
            var challenge = Linking ? null : await HttpContext.RequestServices.GetRequiredService<FederationAccounts>().BeginAsync(identity.Key, token);
            Ticket = HttpContext.RequestServices.GetRequiredService<ReviewProtection>().Seal(Response, Linking ? intent : null, identity, challenge);
        }
        return Page();
    }
}
