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
        Assert.Equal("NotYetValid", InventoryValidity.Classify(Signing, Start - 1));
        Assert.Equal("Valid", InventoryValidity.Classify(Signing, Start));
        Assert.Equal("Valid", InventoryValidity.Classify(Signing, End - 30 * Day - 1));
        Assert.Equal("Expiring", InventoryValidity.Classify(Signing, End - 30 * Day));
        Assert.Equal("Expiring", InventoryValidity.Classify(Signing, End - 1));
        Assert.Equal("Expired", InventoryValidity.Classify(Signing with { Role = "Retiring" }, End));
    }
}
