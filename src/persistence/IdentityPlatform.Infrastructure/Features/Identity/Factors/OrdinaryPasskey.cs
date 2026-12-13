using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Binds the encrypted ordinary enrollment to the exact native credential, including devices without counters.</summary>
internal sealed record OrdinaryPasskey(string Fingerprint, long After)
{
    /// <summary>Excludes mutable signature counters and backup status from the stable credential identity.</summary>
    internal static string Identify(UserPasskeyInfo key) => Identify(key.CredentialId, key.PublicKey);

    /// <summary>Uses the same unambiguous encoding for tracked manager results and independent persisted reads.</summary>
    internal static string Identify(byte[] credential, byte[] publicKey) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new[] { credential, publicKey })));

    /// <summary>Invalidates outstanding assertions without moving the replay boundary backward across replicas.</summary>
    internal OrdinaryPasskey Invalidate(TimeProvider clock, long accepted = 0) =>
        this with
        {
            After = Math.Max(Math.Max(After, accepted), clock.GetUtcNow().UtcTicks)
        };
}
