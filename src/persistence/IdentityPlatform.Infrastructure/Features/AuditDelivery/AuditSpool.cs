using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.Protection;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Publish one closed, deterministic document per journal event to an operator-owned private directory.</summary>
internal sealed class AuditSpool(string directory)
{
    private const string Domain = "audit-handoff-v1/", Extension = ".json", Partial = ".partial-", Separator = "/";
    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private const int Version = 1, KeyLength = SHA256.HashSizeInBytes * 2;

    /// <summary>Use an event key, never the potentially shared operation correlation, for receiver deduplication.</summary>
    internal static string Key(AuditDispatch dispatch) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(Domain + dispatch.Journal + Separator + dispatch.EventId)));

    /// <summary>Resolve only the deterministic final filename. Temporary paths are never evidence.</summary>
    internal static string FileName(AuditDispatch dispatch) => Key(dispatch) + Extension;

    /// <summary>Produce the same versioned bytes for publication, replay and independent read-only comparison.</summary>
    internal static byte[] Encode(AuditDispatch dispatch, AuditEntry entry) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            version = Version,
            id = Key(dispatch),
            journal = dispatch.Journal.ToString(),
            audit = entry
        }, JsonSerializerOptions.Web);

    /// <summary>Recover a lost acknowledgement only when every byte of the existing private file matches.</summary>
    internal async Task PublishAsync(AuditDispatch dispatch, AuditEntry entry, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        await StoreAsync(Key(dispatch), Encode(dispatch, entry), token);
    }

    /// <summary>Commit a bounded document without replacement. Only a canonical event key can select the destination.</summary>
    internal async Task StoreAsync(string key, byte[] bytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (key.Length != KeyLength || !key.All(char.IsAsciiHexDigitUpper) || bytes.Length is 0 or > (int)PrivateStorage.MaximumFileBytes)
        {
            throw new InvalidDataException();
        }
        var root = PrivateStorage.RequireDirectory(directory);
        var destination = Path.Combine(root, key + Extension);
        if (!File.Exists(destination))
        {
            await CreateAsync(destination, bytes, token);
        }
        token.ThrowIfCancellationRequested();
        var actual = PrivateStorage.ReadBoundedFile(PrivateStorage.RequireCredentialFile(destination));
        if (!actual.AsSpan().SequenceEqual(bytes))
        {
            throw new InvalidDataException();
        }
        AuditDirectory.Flush(root);
    }

    /// <summary>Expose complete bytes with no replacement. A racing publisher must pass the same replay check.</summary>
    private static async Task CreateAsync(string destination, byte[] bytes, CancellationToken token)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        var temporary = destination + Partial + Guid.NewGuid();
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            UnixCreateMode = Private,
            Options = FileOptions.Asynchronous
        };
        var stream = new FileStream(temporary, options);
        try
        {
            await using (stream)
            {
                await stream.WriteAsync(bytes, token);
                stream.Flush(flushToDisk: true);
            }
            token.ThrowIfCancellationRequested();
            try
            {
                File.Move(temporary, destination, overwrite: false);
            }
            catch (IOException) when (File.Exists(destination)) { }
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
