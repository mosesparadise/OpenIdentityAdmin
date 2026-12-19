using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;

namespace IdentityPlatform.Infrastructure.Features.AuditIntegrity;

/// <summary>Frame verified bytes in native journal order. Only the aggregate leaves the reader.</summary>
internal sealed class EvidenceDigest : IDisposable
{
    private const string Version = "audit-evidence-v1";
    private readonly IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private int count;

    /// <summary>Commit the complete acknowledged receipt and exact projection. A length prefix separates arbitrary document bytes.</summary>
    internal void Append(AuditDispatch receipt, byte[] document)
    {
        var frame = FormattableString.Invariant(
            $"{receipt.EventId:D}|{receipt.Revision:D}|{receipt.Attempts}|{receipt.DeliveredAt!.Value}|{document.Length}:");
        hash.AppendData(Encoding.ASCII.GetBytes(frame));
        hash.AppendData(document);
        count++;
    }

    /// <summary>The caller emits this candidate only after reaching the end of a clean nonempty sweep.</summary>
    internal string Finish(Guid snapshot, string provider, AuditJournal journal)
    {
        ArgumentOutOfRangeException.ThrowIfZero(count);
        var digest = Convert.ToHexString(hash.GetHashAndReset());
        return FormattableString.Invariant($"{Version}|{snapshot:D}|{provider}|{journal}|{count}|{digest}");
    }

    /// <summary>Release native digest state on every exit, including an interrupted sweep.</summary>
    public void Dispose() => hash.Dispose();
}
