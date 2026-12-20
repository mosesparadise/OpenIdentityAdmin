using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.AuthServer.Features.Issuer.Credentials;

/// <summary>Copy only public fingerprints, configured roles and validity from already loaded credentials.</summary>
internal static class IssuerInventory
{
    /// <summary>Keep staged and retained credentials separate, even when dates overlap.</summary>
    internal static CertificateInfo[] Project(IssuerCredentials source) =>
    [
        .. TokenKeys(source.SigningKeys, Inventory.Signing),
        .. TokenKeys(source.EncryptionKeys, Inventory.Encryption),
        Describe(source.Wrapping, Inventory.Wrapping, Inventory.Active),
        .. source.WrappingDecryptors.Skip(1).Select(key => Describe(key, Inventory.Wrapping, Inventory.Retiring))
    ];

    /// <summary>Use the same explicit active selection as issuance.</summary>
    private static IEnumerable<CertificateInfo> TokenKeys(IssuerKeySet set, string purpose)
    {
        yield return Describe(set.Active, purpose, Inventory.Active);
        if (set.Staged is { } next)
        {
            yield return Describe(next, purpose, Inventory.Staged);
        }
        foreach (var previous in set.Previous)
        {
            yield return Describe(previous, purpose, Inventory.Retiring);
        }
    }

    /// <summary>Distinguish a certificate reissue from a change of public key using SHA-256 over DER and SPKI.</summary>
    private static CertificateInfo Describe(X509Certificate2 certificate, string purpose, string role) =>
        new(purpose, role, certificate.GetCertHashString(HashAlgorithmName.SHA256),
            Convert.ToHexString(SHA256.HashData(certificate.PublicKey.ExportSubjectPublicKeyInfo())),
            new DateTimeOffset(certificate.NotBefore.ToUniversalTime()).ToUnixTimeSeconds(),
            new DateTimeOffset(certificate.NotAfter.ToUniversalTime()).ToUnixTimeSeconds());
}
