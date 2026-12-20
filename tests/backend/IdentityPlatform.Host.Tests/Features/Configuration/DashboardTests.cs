using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Check the finite public dashboard contract independently of storage and HTTP framing.</summary>
public sealed class DashboardTests
{
    private const string Id = "1e887627-d13c-47ac-a419-7ff3e5af7ec2";
    private const string Unknown = "private", Invalid = "InvalidTokenLifetime", Missing = "MissingPkce";

    /// <summary>Exclude arbitrary database values and alternate identifiers from readable records.</summary>
    [Fact]
    public void Given_StoredValues_When_Projecting_Then_OnlyFixedReasonsAndCanonicalIdsArePublic()
    {
        Assert.True(DashboardRules.Identifier(Id));
        Assert.False(DashboardRules.Identifier(Id.ToUpperInvariant()));
        Assert.False(DashboardRules.Identifier(Guid.Empty.ToString()));
        Assert.Null(DashboardRules.Rule(Unknown));
        Assert.Equal("ExcessiveTokenLifetime", DashboardRules.Rule(Invalid));
        Assert.Equal("MissingPkce", DashboardRules.Rule(Missing));
    }
}
