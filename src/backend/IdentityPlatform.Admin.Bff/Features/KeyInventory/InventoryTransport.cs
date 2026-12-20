using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.Admin.Bff.Features.KeyInventory;

/// <summary>Verify the API response as an untrusted, expiring observation before returning it to the browser.</summary>
internal static class InventoryTransport
{
    /// <summary>Bind every validity label to the same API second and refuse a deadline beyond the report lifetime.</summary>
    internal static InventoryReport Parse(byte[] bytes, DateTimeOffset now)
    {
        var report = ApplicationJson.Parse<InventoryReport>(bytes);
        if (report.Items is null || report.Items.Count > Inventory.Maximum ||
            !InventoryPolicy.Recent(report.CapturedAt, report.ObservedAt) ||
            !InventoryPolicy.Recent(report.ObservedAt, now.ToUnixTimeSeconds()) ||
            report.ExpiresAt.Offset != TimeSpan.Zero || report.ExpiresAt <= now ||
            report.ExpiresAt > DateTimeOffset.FromUnixTimeSeconds(report.CapturedAt + InventoryPolicy.MaximumAgeSeconds) ||
            report.Items.Any(row => row?.Certificate is null) ||
            !InventoryPolicy.Complete(report.Items.Select(row => row.Certificate).ToArray()) ||
            report.Items.Any(row => row.Validity != InventoryValidity.Classify(row.Certificate, report.ObservedAt)))
        {
            throw new InvalidDataException();
        }
        return report;
    }
}
