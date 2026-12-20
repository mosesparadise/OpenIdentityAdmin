using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using IdentityPlatform.AuthServer.Features.Issuer.DataProtection;
using IdentityPlatform.Infrastructure.Features.Protection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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

    /// <summary>Reject wrong issuer, stale/future time, unsafe modes and ambiguous or oversized documents.</summary>
    [Fact]
    public void Given_Snapshot_When_Reading_Then_BindIdentityTimeAndExactSchema()
    {
        const string foreign = "https://other.invalid/", duplicate = "{\"version\":1,";
        const int age = 900, limit = 16_384;
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        using var fixture = new IssuerMaterialFixture();
        var root = Directory.CreateDirectory(Path.Combine(fixture.Root, DirectoryName), Private).FullName;
        var now = DateTimeOffset.UtcNow;
        using var source = IssuerCredentials.Load(fixture.Configuration, now);
        var captured = now.ToUnixTimeSeconds();
        InventoryFile.Publish(root, source.Issuer, captured, IssuerInventory.Project(source));
        var future = now.AddHours(1);
        var result = InventoryFile.Read(root, source.Issuer, captured, future);
        Assert.Equal(captured + age, result.ExpiresAt.ToUnixTimeSeconds());
        Assert.Equal(3, result.Items.Count);
        Assert.Equal(now, InventoryFile.Read(root, source.Issuer, captured, now).ExpiresAt);
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Read(root, new(foreign), captured, future));
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Read(root, source.Issuer, captured - 1, future));
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Read(root, source.Issuer, captured + age, future));
        var file = Assert.Single(Directory.GetFiles(root));
        File.WriteAllText(file, duplicate + File.ReadAllText(file)[1..]);
        Assert.Throws<InvalidDataException>(() => InventoryFile.Read(root, source.Issuer, captured, future));
        File.WriteAllBytes(file, new byte[limit + 1]);
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Read(root, source.Issuer, captured, future));
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.GroupRead);
        Assert.Throws<ProtectionMaterialException>(() => InventoryFile.Read(root, source.Issuer, captured, future));
    }

    /// <summary>Opt-in only, after start. Losing report storage must leave the issuer available.</summary>
    [Fact]
    public async Task Given_OptIn_When_HostStarts_Then_PublishAfterStartupAndIsolateStorageFailure()
    {
        const int timeoutSeconds = 10;
        if (!OperatingSystem.IsLinux())
        {
            throw new PlatformNotSupportedException();
        }
        using var fixture = new IssuerMaterialFixture();
        var root = Directory.CreateDirectory(Path.Combine(fixture.Root, DirectoryName), Private).FullName;
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(fixture.Settings);
        builder.Configuration[InventoryFile.Setting] = root;
        using var credentials = builder.Services.AddIssuerProtection(builder.Configuration);
        using var app = builder.Build();
        var publisher = Assert.Single(app.Services.GetServices<IHostedService>().OfType<InventoryPublisher>());
        Assert.Empty(Directory.GetFiles(root));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        await app.StartAsync(deadline.Token);
        try
        {
            while (!File.Exists(Path.Combine(root, InventoryFile.Name)))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(1), deadline.Token);
            }
            Directory.Delete(root, recursive: true);
            Assert.False(publisher.Publish());
        }
        finally
        {
            await app.StopAsync(deadline.Token);
        }
    }
}
