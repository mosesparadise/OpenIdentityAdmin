using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Compare projected public data with independently loaded synthetic credentials.</summary>
public sealed class KeyInventoryProjectionTests
{
    /// <summary>Exercise overlap, future activation and retained decryption with an expired certificate.</summary>
    [Fact]
    public void Given_Overlap_When_Reporting_Then_ConfiguredRolesAreIndependentOfDates()
    {
        const string staged = "Signing:Staged", retained = "Encryption:Previous:0";
        const int history = -3, previousEncryption = 3, previousWrapper = 5;
        using var fixture = new IssuerMaterialFixture();
        var now = DateTimeOffset.UtcNow;
        fixture.AddCertificate(staged, X509KeyUsageFlags.DigitalSignature, notBefore: now.AddDays(1));
        fixture.AddCertificate(retained, X509KeyUsageFlags.KeyEncipherment,
            notBefore: now.AddDays(history), notAfter: now.AddDays(-1));
        fixture.RetainCurrentWrapper();
        using var source = IssuerCredentials.Load(fixture.Configuration, now);
        var items = IssuerInventory.Project(source);
        Assert.True(InventoryPolicy.Complete(items));
        Assert.Equal(6, items.Length);
        Assert.Equal(source.Signing.GetCertHashString(HashAlgorithmName.SHA256), items[0].CertificateSha256);
        using var key = source.Signing.GetRSAPublicKey()!;
        Assert.Equal(Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo())), items[0].KeySha256);
        Assert.Equal("Staged", items[1].Role);
        Assert.Equal("NotYetValid", InventoryValidity.Classify(items[1], now.ToUnixTimeSeconds()));
        Assert.Equal("Expired", InventoryValidity.Classify(items[previousEncryption], now.ToUnixTimeSeconds()));
        Assert.Equal("Retiring", items[previousEncryption].Role);
        Assert.Equal("Wrapping", items[previousWrapper].Purpose);
        Assert.Equal("Retiring", items[previousWrapper].Role);
    }
}
