using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.Infrastructure.Features.Protection;

/// <summary>File-only issuer binding, deliberately omitted from management responses.</summary>
internal sealed record InventorySnapshot(int Version, string Issuer, long CapturedAt, CertificateInfo[] Items);

/// <summary>One issuer writer per dedicated private directory. Readers require only a read-only mount.</summary>
internal static class InventoryFile
{
    internal const string Setting = "Identity:KeyInventory:Directory";
    internal const string Name = "issuer-inventory-v1.json";
    private const string TempFormat = "N";
    private const int Version = 1, MaximumBytes = 16_384;

    /// <summary>Write only validated public fields. Atomically replace the last complete generation after flushing.</summary>
    internal static void Publish(string directory, Uri issuer, long captured, CertificateInfo[] items)
    {
        var root = PrivateStorage.RequireDirectory(directory);
        if (!OperatingSystem.IsLinux() || !InventoryPolicy.Complete(items) || !InventoryPolicy.Recent(captured, captured))
        {
            throw new ProtectionMaterialException();
        }
        var data = JsonSerializer.SerializeToUtf8Bytes(new InventorySnapshot(Version, issuer.AbsoluteUri, captured, items), ApplicationJson.Options);
        if (data.Length > MaximumBytes)
        {
            throw new ProtectionMaterialException();
        }
        var temporary = Path.Combine(root, Guid.NewGuid().ToString(TempFormat));
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        };
        var file = new FileStream(temporary, options);
        try
        {
            using (file)
            {
                file.Write(data);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, Path.Combine(root, Name), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>Require a bounded private file, strict schema and a recent report from the exact trusted issuer.</summary>
    internal static InventoryReport Read(string? directory, Uri issuer, long now, DateTimeOffset expiry)
    {
        var root = PrivateStorage.RequireDirectory(directory);
        var path = PrivateStorage.RequireCredentialFile(Path.Combine(root, Name));
        var bytes = PrivateStorage.ReadBoundedFile(path, MaximumBytes);
        var snapshot = ApplicationJson.Parse<InventorySnapshot>(bytes);
        if (snapshot.Version != Version || snapshot.Issuer != issuer.AbsoluteUri ||
            !InventoryPolicy.Recent(snapshot.CapturedAt, now) || !InventoryPolicy.Complete(snapshot.Items))
        {
            throw new ProtectionMaterialException();
        }
        var rows = snapshot.Items.Select(item => new InventoryEntry(item, InventoryValidity.Classify(item, now))).ToArray();
        var cutoff = DateTimeOffset.FromUnixTimeSeconds(snapshot.CapturedAt).AddSeconds(InventoryPolicy.MaximumAgeSeconds);
        return new(snapshot.CapturedAt, now, rows, expiry < cutoff ? expiry : cutoff);
    }
}
