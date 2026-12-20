using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.KeyInventory;

/// <summary>Public identifiers and UTC Unix seconds for one loaded issuer certificate.</summary>
/// <example><code>var fingerprint = report.Items[0].Certificate.KeySha256;</code></example>
public sealed record CertificateInfo(string Purpose, string Role, string CertificateSha256, string KeySha256, long NotBefore, long NotAfter);

/// <summary>Configured role and validity are independent during rotation.</summary>
/// <example><code>var status = report.Items[0].Validity;</code></example>
public sealed record InventoryEntry(CertificateInfo Certificate, string Validity);

/// <summary>One issuer observation released within the caller's authorization deadline.</summary>
/// <example><code>var capture = DateTimeOffset.FromUnixTimeSeconds(report.CapturedAt);</code></example>
public sealed record InventoryReport(long CapturedAt, long ObservedAt,
    [property: MaxLength(Inventory.Maximum)] IReadOnlyList<InventoryEntry> Items, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Versioned vocabulary for a single designated issuer instance.</summary>
/// <example><code>var active = item.Role == Inventory.Active;</code></example>
public static class Inventory
{
    internal const string Permission = "keys.read";
    internal const string Route = "/key-inventory", ApiPath = "/api/v1" + Route, BrowserPath = "/bff" + ApiPath;
    public const string Signing = "Signing", Encryption = "Encryption", Wrapping = "Wrapping";
    public const string Active = "Active", Staged = "Staged", Retiring = "Retiring";
    internal const int Maximum = 17;
}
