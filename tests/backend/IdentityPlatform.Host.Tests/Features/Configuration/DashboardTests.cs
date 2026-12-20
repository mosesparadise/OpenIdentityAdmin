using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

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

    /// <summary>Check exact expiry, incomplete first attempts, retained results and retirement priority.</summary>
    [Fact]
    public void Given_InterruptedAttempt_When_Filtering_Then_LastSuccessAndWorkStateAreIndependent()
    {
        const long now = 1000, previous = 900;
        var item = new DashboardItem(Id, false, Guid.NewGuid(), null, now, now, 1, []);
        Assert.True(Match(DashboardQuery.Pending));
        Assert.True(Match(DashboardQuery.Interrupted));
        Assert.False(Match(DashboardQuery.Running));
        Assert.False(Match(DashboardQuery.Clean));
        item = item with { CompletedAt = previous, LeaseUntil = now + 1 };
        Assert.True(Match(DashboardQuery.Clean));
        Assert.True(Match(DashboardQuery.Running));
        item = item with { Retired = true };
        Assert.True(Match(DashboardQuery.Retired));
        Assert.False(Match(DashboardQuery.Clean));
        Assert.False(Match(DashboardQuery.Running));

        // Apply one public state with no rule selection.
        bool Match(string state) => DashboardStatus.Matches(item, now, new(null, state, null, null, string.Empty));
    }

    /// <summary>Refuse provider aliases and preserve the original finite reason even after resolution.</summary>
    [Fact]
    public void Given_StoredHistory_When_Joining_Then_OnlyExactIdentifiersCanContribute()
    {
        var issue = ConfigurationIssue.Open(Id, Invalid, 0);
        issue.Observe(null, 1);
        var item = DashboardReader.Project(Id, true, null, [issue]);
        var result = Assert.Single(item.Issues);
        Assert.Equal(Invalid, result.Reason);
        Assert.Equal(1, result.ResolvedAt);
        Assert.Throws<InvalidDataException>(() => DashboardReader.Project(Id, false, new() { ApplicationId = Id + ' ' }, []));
        Assert.Throws<InvalidDataException>(() => DashboardReader.Project(Id, false, null, [ConfigurationIssue.Open(Id + ' ', Missing, 0)]));
    }
}
