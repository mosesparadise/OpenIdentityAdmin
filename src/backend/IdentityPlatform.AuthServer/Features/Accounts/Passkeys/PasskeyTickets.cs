using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using Microsoft.AspNetCore.DataProtection;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Keeps opaque native ceremony state outside Identity's application and external sign-in cookies.</summary>
internal sealed class PasskeyTickets(IDataProtectionProvider ring, FactorProtectionOptions profile, TimeProvider clock)
{
    internal const string Manage = "/account/passkeys", Login = "/account/passkey";
    internal const string Cookie = "__Host-ordinary-passkey";
    internal static readonly TimeSpan Lifetime = PasskeyTicket.Lifetime;
    private const string Purpose = "IdentityPlatform.OrdinaryPasskey.v1";
    private readonly IDataProtector root = ring.CreateProtector(Purpose, profile.Issuer.AbsoluteUri);

    private const string AdministratorPurpose = "IdentityPlatform.AdministratorPasskey.v1";
    private const string AdminCookie = "__Host-administrator-passkey";
    private readonly IDataProtector administrator = ring.CreateProtector(AdministratorPurpose, profile.Issuer.AbsoluteUri);

    /// <summary>Protects administrator management independently of all ordinary credentials and sign-in challenges.</summary>
    internal string SealAdministrator(string session, string state) => Protect(AdministratorSession(session), state);

    /// <summary>Requires the same named administrator session which began this form.</summary>
    internal PasskeyTicket? ReadAdministrator(string session, string? value) => Open(AdministratorSession(session), value);

    /// <summary>Includes the protected entry proof in the purpose and isolates simultaneous application tabs.</summary>
    internal void BeginAdministrator(HttpResponse response, string state, IssuerContinuationRequest? request) =>
        response.Cookies.Append(AdminCookie + request?.IntentDigest, Protect(AdministratorLogin(request), state), SessionBrowser.Options());

    /// <summary>Consumes the browser proof for exactly one intent or the standalone route.</summary>
    internal PasskeyTicket? FinishAdministrator(HttpContext context, IssuerContinuationRequest? request)
    {
        var name = AdminCookie + request?.IntentDigest;
        context.Response.Cookies.Delete(name, SessionBrowser.Options());
        return Open(AdministratorLogin(request), context.Request.Cookies[name]);
    }

    /// <summary>Separates application and standalone login purposes from credential-management forms.</summary>
    private IDataProtector AdministratorLogin(IssuerContinuationRequest? request) => request is null
        ? administrator.CreateProtector(Login) : administrator.CreateProtector(Login, request.IntentDigest, request.BrowserDigest);

    /// <summary>Uses only a digest of the random administrator handle in diagnostics.</summary>
    private IDataProtector AdministratorSession(string session) =>
        administrator.CreateProtector(Manage, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(session))));

    /// <summary>Keeps the raw session handle out of protection-purpose diagnostics.</summary>
    private IDataProtector ForSession(string handle) =>
        root.CreateProtector(Manage, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(handle))));

    /// <summary>Binds a creation or removal form to the exact live session which requested it.</summary>
    internal string Seal(string handle, string state) => Protect(ForSession(handle), state);

    /// <summary>Rejects a form copied from a different session even for the same owner.</summary>
    internal PasskeyTicket? Read(string handle, string? ticket) => Open(ForSession(handle), ticket);

    /// <summary>Only the originating browser receives the discoverable assertion challenge state.</summary>
    internal void Issue(HttpResponse response, string state) =>
        response.Cookies.Append(Cookie, Protect(root.CreateProtector(Login), state), SessionBrowser.Options());

    /// <summary>Requires a fresh protected cookie with the dedicated assertion purpose.</summary>
    internal PasskeyTicket? Assertion(HttpRequest request) => Open(root.CreateProtector(Login), request.Cookies[Cookie]);

    /// <summary>Rejects clock rollback and the closed expiry boundary before committing any credential use.</summary>
    internal bool Current(PasskeyTicket ticket) => ticket.Current(clock);

    /// <summary>Protects native state and the original timestamp together for the configured issuer.</summary>
    private string Protect(IDataProtector protector, string state) =>
        protector.Protect(JsonSerializer.Serialize(new PasskeyTicket(state, clock.GetUtcNow().UtcTicks)));

    /// <summary>Rejects unknown keys and malformed forms without logging client material.</summary>
    private PasskeyTicket? Open(IDataProtector protector, string? value)
    {
        if (value is not { Length: > 0 and <= AccountPolicy.FormValueLength })
        {
            return null;
        }
        try
        {
            var ticket = JsonSerializer.Deserialize<PasskeyTicket>(protector.Unprotect(value));
            return ticket is not null && Current(ticket) ? ticket : null;
        }
        catch (Exception error) when (error is CryptographicException or JsonException) { return null; }
    }
}
