using IdentityPlatform.Core.Features.KeyInventory;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Exercise public projections and time boundaries independently of the issuer clock.</summary>
public sealed class KeyInventoryTests
{
    private const long Start = 1_800_000_000, Day = 86_400, End = Start + 60 * Day;
    private static readonly CertificateInfo Signing = new("Signing", "Active", new('A', 64), new('B', 64), Start, End);

    /// <summary>Verify exact instants and keep the expiry signal on retained records.</summary>
    [Fact]
    public void Given_Rotation_When_InspectingValidity_Then_AlertBoundariesAreExact()
    {
        const long warning = 30 * Day;
        const string retained = "Retiring";
        Assert.Equal("NotYetValid", InventoryValidity.Classify(Signing, Start - 1));
        Assert.Equal("Valid", InventoryValidity.Classify(Signing, Start));
        Assert.Equal("Valid", InventoryValidity.Classify(Signing, End - warning - 1));
        Assert.Equal("Expiring", InventoryValidity.Classify(Signing, End - warning));
        Assert.Equal("Expiring", InventoryValidity.Classify(Signing, End - 1));
        Assert.Equal("Expired", InventoryValidity.Classify(Signing with { Role = retained }, End));
    }

    private static readonly CertificateInfo Encryption = Signing with { Purpose = "Encryption", KeySha256 = new('C', 64), CertificateSha256 = new('D', 64) };
    private static readonly CertificateInfo Wrapping = Signing with { Purpose = "Wrapping", KeySha256 = new('E', 64), CertificateSha256 = new('F', 64) };

    /// <summary>Accept a complete rotation and refuse aliases, missing and impossible records.</summary>
    [Fact]
    public void Given_Observation_When_Validating_Then_RequireEveryPurposeAndDistinctPublicKeys()
    {
        const int digest = 64, age = 900;
        const string staged = "Staged", wrapper = "Wrapping", active = "Active";
        var extra = Signing with { Role = staged, KeySha256 = new('1', digest), CertificateSha256 = new('2', digest) };
        Assert.True(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, extra]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra with { Purpose = wrapper }]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra with { Role = active }]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra with { KeySha256 = Signing.KeySha256 }]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra with { CertificateSha256 = new('f', digest) }]));
        Assert.False(InventoryPolicy.Complete([Signing, Encryption, Wrapping, extra with { NotAfter = Start }]));
        Assert.True(InventoryPolicy.Recent(Start, Start + age - 1));
        Assert.False(InventoryPolicy.Recent(Start, Start + age));
        Assert.False(InventoryPolicy.Recent(Start, Start - 1));
    }
}
