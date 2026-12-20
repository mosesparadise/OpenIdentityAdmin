using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Worker.Composition;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Host.Tests.Features.Configuration;

/// <summary>Exercise actual Worker composition and the versioned configuration issue and lease boundaries.</summary>
public sealed class FindingLifecycleTests
{
    private const string Enabled = "ConfigurationHealth:Enabled", Provider = "Database:Provider", Postgres = "PostgreSql";
    private const string Platform = "ConnectionStrings:platform", Unused = "Host=localhost;Database=unused";
    private const string Id = "synthetic", Other = "other", Invalid = "private-canary";
    private const string Long = "ExcessiveTokenLifetime", Malformed = "InvalidTokenLifetime", Redirect = "UnsafeRedirect";
    private const long Now = 1700000000, Duration = 90, Hour = 3600;
    private const int Second = 2, Last = 3;

    /// <summary>Freeze activation at startup. Resolving the processor must never require a session connection.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Given_WorkerStartup_When_EvaluationIsSelected_Then_OnlyExplicitActivationRegistersTheProcessor(string? raw, bool active)
    {
        var builder = Worker();
        if (raw is not null)
        {
            builder.Configuration[Enabled] = raw;
        }
        builder.ConfigureServices();
        builder.Configuration[Enabled] = (!active).ToString();
        await using var app = builder.Build();
        var workers = app.Services.GetServices<IHostedService>().OfType<ConfigurationWorker>().ToArray();
        Assert.DoesNotContain(builder.Services, service => service.ServiceType == typeof(AdminSessionDbContext));
        if (active)
        {
            var worker = Assert.Single(workers);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => worker.PollAsync(new CancellationToken(true)));
        }
        else
        {
            Assert.Empty(workers);
        }
    }

    /// <summary>Refuse malformed activation, nested options and command settings on this host without echoing values.</summary>
    [Theory]
    [InlineData("ConfigurationHealth")]
    [InlineData("ConfigurationHealth:Page")]
    [InlineData("ConfigurationHealth:Enabled:Extra")]
    [InlineData(Enabled)]
    public void Given_UnknownConfiguration_When_ComposingWorker_Then_InvalidOptionsAreRejected(string key)
    {
        var builder = Worker();
        builder.Configuration[key] = Invalid;
        var error = Assert.Throws<ArgumentException>(() => builder.ConfigureServices());
        Assert.DoesNotContain(Invalid, error.Message, StringComparison.Ordinal);
    }

    /// <summary>Both lifetime findings map to the same stable issue. Resolution and reopening preserve distinct observation times.</summary>
    [Fact]
    public void Given_LifetimeReasonDrift_When_Reevaluated_Then_OnlyARecurrenceIncrementsTheCount()
    {
        var issue = ConfigurationIssue.Open(Id, Long, Now);
        issue.Observe(Malformed, Now + 1);
        Assert.Equal(ConfigurationRule.Lifetime, issue.Rule);
        Assert.Equal(1, issue.Version);
        Assert.Equal(1, issue.Occurrences);
        Assert.Equal(Malformed, issue.Reason);
        Assert.Equal(Now + 1, issue.LastSeenAt);
        issue.Observe(null, Now + Second);
        issue.Observe(null, Now + Last);
        Assert.Equal(Now + Second, issue.ResolvedAt);
        Assert.Throws<InvalidDataException>(() => issue.Observe(Long, Now + 1));
        issue.Observe(Long, Now + Hour);
        Assert.Equal(Now, issue.FirstSeenAt);
        Assert.Equal(Now + Hour, issue.OpenedAt);
        Assert.Equal(Second, issue.Occurrences);
        Assert.Null(issue.ResolvedAt);
        Assert.Throws<InvalidDataException>(() => issue.Observe(Redirect, Now + Hour));
        Assert.Throws<InvalidDataException>(() => ConfigurationIssue.Open(Id, Invalid, Now));
    }

    /// <summary>Test each revision, expiry at equality, retry budget and cooldown independently of the implementation constants.</summary>
    [Fact]
    public void Given_AbandonedClaims_When_ReplacingTheOwner_Then_ExpiryAndCooldownCannotExtendTheLease()
    {
        var job = new ConfigurationJob { ApplicationId = Id };
        var first = job.Claim(Now)!;
        Assert.False(job.Owns(first, Now - 1));
        Assert.False(job.Owns(first with
        {
            ApplicationId = Other
        }, Now));
        Assert.True(job.Owns(first, Now + Duration - 1));
        Assert.Null(job.Claim(Now + Duration - 1));
        var next = job.Claim(Now + Duration)!;
        Assert.NotEqual(first.Revision, next.Revision);
        Assert.False(job.Owns(first, Now));
        Assert.Throws<InvalidOperationException>(() => job.Complete(first, Now));
        var final = job.Claim(Now + Second * Duration)!;
        Assert.Equal(Last, job.Attempts);
        Assert.False(job.Owns(final, final.ClaimedAt + Duration));
        Assert.Null(job.Claim(final.ClaimedAt + Hour - 1));
        var recovery = job.Claim(final.ClaimedAt + Hour)!;
        Assert.Equal(1, job.Attempts);
        job.Complete(recovery, recovery.ClaimedAt);
        Assert.False(job.Owns(recovery, recovery.ClaimedAt));
        Assert.Equal(0, job.Attempts);
        Assert.Equal(recovery.ClaimedAt, job.CompletedAt);
        Assert.Equal(recovery.ClaimedAt + Hour, job.DueAt);
    }

    /// <summary>Use a model-only connection. These tests never start database activity.</summary>
    private static WebApplicationBuilder Worker()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration[Provider] = Postgres;
        builder.Configuration[Platform] = Unused;
        return builder;
    }
}
