using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Client;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Retains only the exact issuer and subject digest of a validated backchannel identity token.</summary>
internal sealed record FederationIdentity(string Key, long Deadline)
{
    private static readonly long LifetimeSeconds = (long)FederationProfile.Lifetime.TotalSeconds;
    private const int MaximumSubject = 255;
    /// <summary>Ignores email, roles, userinfo and merged claims even when the provider labels them verified.</summary>
    internal static ValueTask CaptureAsync(OpenIddictClientEvents.ProcessAuthenticationContext context)
    {
        var http = context.Transaction.GetHttpRequest()?.HttpContext;
        var profile = http?.RequestServices.GetRequiredService<FederationProfile>();
        var principal = context.BackchannelIdentityTokenPrincipal;
        var now = context.Options.TimeProvider!.GetUtcNow().ToUnixTimeSeconds();
        if (profile is null || context.StateTokenPrincipal?.GetExpirationDate() is not { } end || end.ToUnixTimeSeconds() <= now ||
            context.Registration.RegistrationId != FederationProfile.Registration ||
            principal is null || principal.GetClaim(Claims.Issuer) != profile.Issuer.AbsoluteUri ||
            !principal.GetClaims(Claims.Audience).SequenceEqual([profile.Client]) ||
            principal.GetClaim(Claims.Subject) is not { Length: > 0 and <= MaximumSubject } subject ||
            subject.Any(value => value is < '!' or > '~') || string.IsNullOrWhiteSpace(principal.GetClaim(Claims.Nonce)) ||
            !NumericDate(principal, Claims.IssuedAt, out var issued) || !NumericDate(principal, Claims.ExpiresAt, out var expires) ||
            issued > now || issued <= now - LifetimeSeconds || expires <= now)
        {
            context.Reject(Errors.InvalidToken);
        }
        else
        {
            http!.Features.Set(new FederationIdentity(Digest(profile.Issuer, subject), Math.Min(end.ToUnixTimeSeconds(), Math.Min(expires, issued + LifetimeSeconds))));
        }
        return default;
    }

    /// <summary>Reads explicit integral public token dates. Private state timestamps do not establish provider freshness.</summary>
    private static bool NumericDate(System.Security.Claims.ClaimsPrincipal principal, string name, out long seconds)
    {
        seconds = 0;
        return principal.FindAll(name).ToArray() is [{ } claim] &&
            claim.ValueType is System.Security.Claims.ClaimValueTypes.Integer or System.Security.Claims.ClaimValueTypes.Integer32 or System.Security.Claims.ClaimValueTypes.Integer64 &&
            long.TryParse(claim.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out seconds);
    }

    /// <summary>Preserves the exact pair across database collations and avoids retaining raw provider identifiers.</summary>
    internal static string Digest(Uri issuer, string subject) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { issuer.AbsoluteUri, subject })));
}
