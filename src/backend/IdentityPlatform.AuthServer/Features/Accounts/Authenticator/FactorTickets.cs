using System.Security.Cryptography;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;

namespace IdentityPlatform.AuthServer.Features.Accounts.Authenticator;

/// <summary>Separates a password-only browser challenge from the account cookie and from a setup form's seed.</summary>
internal sealed class FactorTickets(IDataProtectionProvider keys, FactorProtectionOptions options, TimeProvider clock, OrdinaryVault vault)
{
    internal const string Codes = "/account/recovery-codes";
    internal const string Verify = "/account/verify", Manage = "/account/authenticator", Recover = "/account/recover-authenticator";
    internal const string Cookie = "__Host-ordinary-challenge";
    private const string Challenge = "IdentityPlatform.OrdinaryChallenge.v1", Stage = "IdentityPlatform.OrdinarySetup.v1";
    internal const int Lifetime = 300;
    private readonly IDataProtector pending = keys.CreateProtector(Challenge, options.Issuer.AbsoluteUri);
    private readonly IDataProtector staging = keys.CreateProtector(Stage, options.Issuer.AbsoluteUri);

    /// <summary>Revokes earlier password-only challenges before publishing an opaque challenge for this browser.</summary>
    internal async Task<string> BeginAsync(PlatformDbContext db, PlatformUser user, OrdinaryMaterial material, CancellationToken token)
    {
        var id = Guid.NewGuid();
        material.Pending = id;
        await vault.SaveAsync(db, material, token);
        var entry = new PasswordChallenge(user.Id, user.SecurityStamp!, id, clock.GetUtcNow().ToUnixTimeSeconds());
        return pending.Protect(JsonSerializer.Serialize(entry));
    }

    /// <summary>Reads only the unexpired password proof purpose.</summary>
    internal PasswordChallenge? Read(string? cookie) => Open<PasswordChallenge>(pending, cookie) is { } entry && Current(entry.Issued) ? entry : null;

    /// <summary>Binds an uninstalled random key to the originating session or password challenge.</summary>
    internal string Seal(string binding, string seed) => staging.Protect(JsonSerializer.Serialize(new SetupKey(seed, clock.GetUtcNow().ToUnixTimeSeconds(), binding)));

    /// <summary>Requires the same independent browser credential alongside the protected form.</summary>
    internal SetupKey? Unseal(string binding, string? ticket) =>
        Open<SetupKey>(staging, ticket) is { } key && key.Binding == binding ? key : null;

    /// <summary>Rejects backward jumps and the exact expiry instant.</summary>
    internal bool Current(long issued)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return now >= issued && now - issued < Lifetime;
    }

    /// <summary>Bounds input and keeps rejected ciphertext and key details out of diagnostics.</summary>
    private static T? Open<T>(IDataProtector protector, string? value) where T : class
    {
        if (value is not { Length: > 0 and <= AccountPolicy.FormValueLength })
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(protector.Unprotect(value));
        }
        catch (Exception error) when (error is CryptographicException or JsonException) { return null; }
    }

    /// <summary>Uses the same host-only, strict HTTPS settings as the issuer account cookie.</summary>
    internal static void Issue(HttpResponse response, string challenge) => response.Cookies.Append(Cookie, challenge, SessionBrowser.Options());

    /// <summary>Expires only the partial authentication cookie.</summary>
    internal static void Clear(HttpResponse response) => response.Cookies.Delete(Cookie, SessionBrowser.Options());
}

/// <summary>Holds no password, session handle or authority beyond finishing the pending factor check.</summary>
internal record AppChallenge(string Subject, string Stamp, Guid Id, long Issued);

/// <summary>Only a password-proven challenge also authorizes lost-device recovery.</summary>
internal sealed record PasswordChallenge(string Subject, string Stamp, Guid Id, long Issued) : AppChallenge(Subject, Stamp, Id, Issued);

/// <summary>Protects a server-generated enrollment key until the original setup form expires.</summary>
internal sealed record SetupKey(string Seed, long Issued, string Binding);
