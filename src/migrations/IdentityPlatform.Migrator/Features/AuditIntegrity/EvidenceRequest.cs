using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Migrator.Features.Operations;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Migrator.Features.AuditIntegrity;

/// <summary>A custody-assigned snapshot and, only for verification, an authenticated baseline.</summary>
internal sealed record EvidenceRequest(Guid Snapshot, string? Baseline)
{
    private const string SnapshotSetting = "AuditEvidence:Snapshot", Record = "AuditEvidence:Record";
    private const string Signature = "AuditEvidence:Signature", PublicKey = "AuditEvidence:PublicKey";
    private const string Invalid = "Invalid audit evidence configuration.";
    internal const string Terminator = "\n";
    private const string SnapshotFormat = "D";
    private const int MaximumInput = 256;

    /// <summary>Never downgrade verification to unsigned capture or accept a page selector for a complete sweep.</summary>
    internal static EvidenceRequest? Read(IConfiguration configuration, MigratorOperation operation, string? page)
    {
        var snapshot = configuration[SnapshotSetting];
        var record = configuration[Record];
        var signature = configuration[Signature];
        var key = configuration[PublicKey];
        var unsigned = record is null && key is null && signature is null;
        if (operation == MigratorOperation.Integrity && snapshot is null && unsigned)
        {
            return null;
        }
        if (page is not null || !Guid.TryParseExact(snapshot, SnapshotFormat, out var id) || id == Guid.Empty)
        {
            throw new ArgumentException(Invalid);
        }
        if (operation == MigratorOperation.CaptureEvidence && unsigned)
        {
            return new(id, null);
        }
        if (operation == MigratorOperation.VerifyEvidence && record is { Length: > 0 and <= MaximumInput } &&
            signature is { Length: > 0 and <= MaximumInput } && key is { Length: > 0 and <= MaximumInput } &&
            Authentic(record, signature, key))
        {
            return new(id, record);
        }
        throw new ArgumentException(Invalid);
    }

    /// <summary>Use the custodian's separately pinned SPKI. Authenticate the ASCII line including its single LF.</summary>
    private static bool Authentic(string record, string signature, string key)
    {
        if (record.Any(character => character is < '!' or > '~'))
        {
            return false;
        }
        try
        {
            using var verifier = ECDsa.Create();
            var publicKey = Convert.FromBase64String(key);
            verifier.ImportSubjectPublicKeyInfo(publicKey, out var read);
            return read == publicKey.Length &&
                verifier.ExportParameters(false).Curve.Oid.Value == ECCurve.NamedCurves.nistP256.Oid.Value &&
                verifier.VerifyData(Encoding.ASCII.GetBytes(record + Terminator), Convert.FromBase64String(signature),
                    HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (Exception error) when (error is FormatException or CryptographicException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
