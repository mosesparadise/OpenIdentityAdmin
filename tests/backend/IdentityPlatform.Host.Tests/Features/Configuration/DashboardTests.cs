using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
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
        Dictionary<string, string[]> fields = new()
        {
            [state] = [open],
            [check] = [Missing]
        };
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
        item = item with
        {
            CompletedAt = previous,
            LeaseUntil = now + 1
        };
        Assert.True(Match(DashboardQuery.Clean));
        Assert.True(Match(DashboardQuery.Running));
        item = item with
        {
            Retired = true
        };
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

    /// <summary>Fail closed on unexpected fields, forged positions and inconsistent upstream evidence.</summary>
    [Fact]
    public void Given_UpstreamPage_When_EvidenceIsAmbiguous_Then_BrowserRejectsIt()
    {
        const long now = 1000;
        var issue = new DashboardIssue(Missing, 1, now, now, now, null, 1);
        var item = new DashboardItem(Id, false, Guid.NewGuid(), now, now + 1, null, 0, [issue]);
        var page = new DashboardPage([item], now, null, DateTimeOffset.UnixEpoch.AddSeconds(now + 1), true, true, false);
        Assert.Equal(issue, Assert.Single(Assert.Single(Parse(page).Items).Issues));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item, item] }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { NextCursor = Id }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item with { Issues = [issue, issue] }] }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item with { Issues = [issue with { Reason = Unknown }] }] }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item with { Revision = Guid.Empty }] }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item with { CompletedAt = now - 1 }] }));
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [item with { Attempts = 1 }] }));
        var inconsistent = item with
        {
            Attempts = 1,
            LeaseUntil = now - 1
        };
        Assert.Throws<InvalidDataException>(() => Parse(page with { Items = [inconsistent] }));
    }

    /// <summary>Exercise strict wire decoding for an unfiltered page.</summary>
    private static DashboardPage Parse(DashboardPage page) =>
        DashboardTransport.Parse(JsonSerializer.SerializeToUtf8Bytes(page, ApplicationJson.Options), DashboardQuery.Parse([])!);

    /// <summary>Never steal an active worker claim, reuse an observation or move a completion backward.</summary>
    [Fact]
    public void Given_ObservedJob_When_ManualCheckCompletes_Then_WorkerAndStaleObserversAreFenced()
    {
        const long start = 1000, lease = 90, interval = 3600;
        var job = new ConfigurationJob { ApplicationId = Id };
        job.CompleteInteractive(Guid.Empty, start);
        Assert.Throws<InvalidOperationException>(() => job.CompleteInteractive(Guid.Empty, start));
        Assert.False(job.CanEvaluate(job.Revision, start - 1));
        var previous = job.Revision;
        var claim = Assert.IsType<EvaluationLease>(job.Claim(start + interval));
        var end = claim.ClaimedAt + lease;
        Assert.False(job.CanEvaluate(claim.Revision, end - 1));
        Assert.False(job.CanEvaluate(previous, end));
        job.CompleteInteractive(claim.Revision, end);
        Assert.Equal(end, job.CompletedAt);
        Assert.Equal(end + interval, job.DueAt);
        Assert.Equal(0, job.Attempts);
        Assert.False(job.Owns(claim, end - 1));
        job.CompleteInteractive(job.Revision, end);
        Assert.False(job.CanEvaluate(claim.Revision, end));
    }

    /// <summary>Require an independently searchable event without leaking an arbitrary supplied actor.</summary>
    [Fact]
    public void Given_CompletedManualCheck_When_Investigating_Then_TheEventUsesReviewedIdentifiers()
    {
        const string actor = "8efbc1a7-0cf0-40bf-b477-d73543c0adae", action = "action";
        var entry = AuditProjection.Platform(EvaluationAudit.Create(actor, Id, 1));
        Assert.Equal("ApplicationConfigurationEvaluated", entry.Action);
        Assert.Equal(Id, entry.TargetId);
        Assert.Equal(actor, entry.ActorId);
        Assert.True(AuditRules.Public(entry));
        Assert.NotNull(AuditQuery.Parse([new(action, [entry.Action])]));
        Assert.Throws<InvalidDataException>(() => EvaluationAudit.Create(Unknown, Id, 1));
    }
}
