using System.Security.Cryptography;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using Microsoft.AspNetCore.DataProtection;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Protects issuer-only handles and confirmation forms with separate Data Protection purposes.</summary>
internal sealed class SessionBrowser(IDataProtectionProvider keys)
{
    internal const string Home = "/account", Login = "/account/sign-in", Logout = "/account/sign-out";
    internal const string CookieName = "__Host-ordinary-account", Confirmation = "Confirmation";
    private const int MaxEnvelope = 512;
    private readonly IDataProtector cookie = keys.CreateProtector("IdentityPlatform.OrdinaryAccount.Cookie.v1");
    private readonly IDataProtector confirmation = keys.CreateProtector("IdentityPlatform.OrdinaryAccount.Logout.v1");

    /// <summary>Reads only the host-bound ordinary cookie, independently of the default authentication scheme.</summary>
    internal string? Handle(HttpRequest request) => Open(cookie, request.Cookies[CookieName]);

    /// <summary>Issues a browser-session cookie after durable admission. The store enforces the absolute deadline.</summary>
    internal void Issue(HttpResponse response, string handle) => response.Cookies.Append(CookieName, cookie.Protect(handle), Options());

    /// <summary>Expires the browser cookie after the reviewed session was ended.</summary>
    internal static void Clear(HttpResponse response) => response.Cookies.Delete(CookieName, Options());

    /// <summary>Creates a form value which cannot be presented as the browser cookie.</summary>
    internal string Review(string handle) => confirmation.Protect(handle);

    /// <summary>Accepts the protected review only alongside its matching current browser session.</summary>
    internal bool Matches(string handle, string? review) => string.Equals(Open(confirmation, review), handle, StringComparison.Ordinal);

    /// <summary>Bounds untrusted envelopes before decryption and treats invalid or retired keys as anonymous.</summary>
    private static string? Open(IDataProtector protector, string? value)
    {
        if (value is not { Length: > 0 and <= MaxEnvelope })
        {
            return null;
        }
        try
        {
            return protector.Unprotect(value);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Uses host-only HTTPS transport without a persistent browser expiry or cross-site delivery.</summary>
    internal static CookieOptions Options() => new()
    {
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Path = AccountPolicy.Root,
        IsEssential = true
    };
}
