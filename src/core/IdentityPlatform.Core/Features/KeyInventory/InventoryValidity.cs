namespace IdentityPlatform.Core.Features.KeyInventory;

/// <summary>Advisory status at the observation second, independent of which certificate is selected for issuance.</summary>
internal static class InventoryValidity
{
    internal const string Pending = "NotYetValid", Expired = "Expired", Warning = "Expiring", Valid = "Valid";
    private static readonly long WarningSeconds = (long)TimeSpan.FromDays(30).TotalSeconds;

    /// <summary>Use an inclusive start and exclusive end, including the exact thirty-day warning boundary.</summary>
    internal static string Classify(CertificateInfo certificate, long now) =>
        now >= certificate.NotAfter ? Expired :
        now < certificate.NotBefore ? Pending :
        certificate.NotAfter - now <= WarningSeconds ? Warning : Valid;
}
