namespace IdentityPlatform.Core.Features.KeyInventory;

/// <summary>Reject partial reports, duplicate identities and impossible role combinations before projection.</summary>
internal static class InventoryPolicy
{
    private const int DigestLength = 64, MaximumRetiring = 4;
    private static readonly string[] Purposes = [Inventory.Signing, Inventory.Encryption, Inventory.Wrapping];
    private static readonly long Earliest = DateTimeOffset.MinValue.ToUnixTimeSeconds();
    private static readonly long Latest = DateTimeOffset.MaxValue.ToUnixTimeSeconds();
    internal const int MaximumAgeSeconds = 15 * 60;

    /// <summary>Use a strict observation window so an old report cannot become current after a restart.</summary>
    internal static bool Recent(long captured, long now) =>
        captured > 0 && captured <= now && now <= Latest && now - captured < MaximumAgeSeconds;

    /// <summary>Check the entire bounded set as a unit, including the required active certificate for every purpose.</summary>
    internal static bool Complete(IReadOnlyList<CertificateInfo>? items)
    {
        if (items is null || items.Count < Purposes.Length || items.Count > Inventory.Maximum)
        {
            return false;
        }
        HashSet<string> keys = new(StringComparer.Ordinal), certificates = new(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (item is null || !Purposes.Contains(item.Purpose) || item.Role is not (Inventory.Active or Inventory.Staged or Inventory.Retiring) ||
                item.NotBefore < Earliest || item.NotAfter > Latest || item.NotBefore >= item.NotAfter ||
                !Digest(item.KeySha256) || !Digest(item.CertificateSha256) ||
                !keys.Add(item.KeySha256) || !certificates.Add(item.CertificateSha256))
            {
                return false;
            }
        }
        return Purposes.All(purpose =>
            items.Count(item => item.Purpose == purpose && item.Role == Inventory.Active) == 1 &&
            items.Count(item => item.Purpose == purpose && item.Role == Inventory.Staged) <= (purpose == Inventory.Wrapping ? 0 : 1) &&
            items.Count(item => item.Purpose == purpose && item.Role == Inventory.Retiring) <= MaximumRetiring);
    }

    /// <summary>Require canonical uppercase SHA-256 hex, never arbitrary upstream text.</summary>
    private static bool Digest(string? value) => value is { Length: DigestLength } && value.All(char.IsAsciiHexDigitUpper);
}
