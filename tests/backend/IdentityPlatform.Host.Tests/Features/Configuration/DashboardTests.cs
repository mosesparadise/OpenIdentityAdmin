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

    /// <summary>Prevent mixed filters from silently continuing an unrelated investigation.</summary>
    [Fact]
    public void Given_ValidSeek_When_ChangingFilters_Then_OnlyTheOriginalQueryContinues()
    {
        const string state = "state", open = "open", check = "rule", cursor = "cursor", target = "application";
        Dictionary<string, string[]> fields = new() { [state] = [open], [check] = [Missing] };
        var query = Assert.IsType<DashboardQuery>(DashboardQuery.Parse(fields));
        fields[cursor] = [query.Position(Id)];
        Assert.Equal(Id, DashboardQuery.Parse(fields)?.After);
        fields[target] = [Id];
        Assert.Null(DashboardQuery.Parse(fields));
        fields.Remove(target);
        fields.Remove(check);
        Assert.Null(DashboardQuery.Parse(fields));
        fields.Remove(cursor);
        fields[state] = [open, open];
        Assert.Null(DashboardQuery.Parse(fields));
    }

    /// <summary>Reject unsupported keys and values before constructing a downstream URI.</summary>
    [Theory]
    [InlineData("application", "not-an-id")]
    [InlineData("state", "Open")]
    [InlineData("rule", "InvalidTokenLifetime")]
    [InlineData("cursor", "bad..")]
    [InlineData("State", "open")]
    [InlineData("rule", "MissingPkce&state=clean")]
    public void Given_InvalidField_When_Parsing_Then_NoQueryIsBuilt(string key, string value) =>
        Assert.Null(DashboardQuery.Parse([new(key, [value])]));
}
