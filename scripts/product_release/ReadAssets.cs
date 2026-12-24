#:property PublishAot=false
#:property RestorePackagesWithLockFile=false
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;

namespace IdentityPlatform.Release;

/// <summary>Reports hashes of embedded resources from candidate files without loading or executing assemblies.</summary>
internal static class ReadAssets
{
    /// <summary>Read all candidates or fail without returning a partial report.</summary>
    private static int Main(string[] paths)
    {
        try
        {
            File.WriteAllBytes(paths[0], JsonSerializer.SerializeToUtf8Bytes(paths.Skip(1).Select(Inspect).ToArray()));
            return 0;
        }
        catch (Exception error) when (error is IOException or BadImageFormatException or ArgumentException or InvalidDataException)
        {
            Console.Error.WriteLine("Invalid assembly resource data.");
            return 1;
        }
    }

    /// <summary>Require unique local manifest entries with complete length-prefixed bytes inside the CLI resource directory.</summary>
    private static Dictionary<string, string> Inspect(string path)
    {
        using var file = File.OpenRead(path);
        using var image = new PEReader(file);
        var reader = image.GetMetadataReader();
        var resources = image.PEHeaders.CorHeader?.ResourcesDirectory ?? throw new BadImageFormatException();
        var section = image.GetSectionData(resources.RelativeVirtualAddress);
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var handle in reader.ManifestResources)
        {
            var entry = reader.GetManifestResource(handle);
            var available = resources.Size - entry.Offset;
            if (!entry.Implementation.IsNil || available < sizeof(int))
            {
                throw new InvalidDataException();
            }

            var data = section.GetReader((int)entry.Offset, (int)available);
            var length = data.ReadInt32();
            if (length <= 0 || length > data.RemainingBytes)
            {
                throw new InvalidDataException();
            }

            var digest = SHA256.HashData(data.ReadBytes(length));
            hashes.Add(reader.GetString(entry.Name), Convert.ToHexStringLower(digest));
        }

        return hashes;
    }
}
