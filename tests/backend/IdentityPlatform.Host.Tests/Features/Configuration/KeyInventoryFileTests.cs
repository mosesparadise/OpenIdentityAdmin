using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using IdentityPlatform.Infrastructure.Features.Protection;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Exercise the Linux handoff with isolated disposable issuer material.</summary>
public sealed class KeyInventoryFileTests
{
    private const string DirectoryName = "report";
    private const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    /// <summary>A rejected publication leaves the last complete report and no private material.</summary>
    [Fact]
    public void Given_ValidReport_When_Replacing_Then_OnlyOneCompletePrivateFileRemains()
    {
        const string timestamp = "capturedAt";
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        using var fixture = new IssuerMaterialFixture();
        var root = Directory.CreateDirectory(Path.Combine(fixture.Root, DirectoryName), Private).FullName;
        var now = DateTimeOffset.UtcNow;
        using var source = IssuerCredentials.Load(fixture.Configuration, now);
        var items = IssuerInventory.Project(source);
        var stamp = now.ToUnixTimeSeconds();
        InventoryFile.Publish(root, source.Issuer, stamp - 1, items);
        InventoryFile.Publish(root, source.Issuer, stamp, items);
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Publish(root, source.Issuer, stamp, []));
        var path = Assert.Single(Directory.GetFiles(root));
        Assert.Equal("issuer-inventory-v1.json", Path.GetFileName(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var fields = document.RootElement.EnumerateObject().ToArray();
        Assert.Equal(["version", "issuer", "capturedAt", "items"], fields.Select(field => field.Name));
        Assert.Equal(stamp, document.RootElement.GetProperty(timestamp).GetInt64());
        Assert.Equal(["purpose", "role", "certificateSha256", "keySha256", "notBefore", "notAfter"],
            fields.Last().Value[0].EnumerateObject().Select(field => field.Name));
    }
}
