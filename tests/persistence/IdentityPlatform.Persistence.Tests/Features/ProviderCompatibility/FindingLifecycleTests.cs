using System.Data.Common;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility.ConfigurationHealthTests;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercise real scheduled evaluations, contention, history and rollback on the two migrated engines.</summary>
public sealed class FindingLifecycleTests
{
    private const string Postgres = "PostgreSql", Sql = "SqlServer", Provider = "Provider";
    private const string Callback = """["https://client.example/callback"]""", Broken = "invalid-json";
    private const string Invalid = """{"tkn_lft:act":"bad"}""", InvalidReason = "InvalidTokenLifetime";
    private const int Hour = 3600, Lease = 90, Rules = 5, Second = 2, Third = 3, Batch = 16;
    private const long Now = 1700000000, Future = 4102444800;
    private const string Requirement = """["ft:pkce"]""";

    /// <summary>An additive empty migration can be reversed. Retained issues prevent a later destructive rollback.</summary>
    [Theory]
    [InlineData(Postgres, Traits = [Provider, Postgres])]
    [InlineData(Sql, Traits = [Provider, Sql])]
    public async Task Given_ManagedDrift_When_WorkerReevaluates_Then_OnlyVerifiedChangesAffectHistory(string provider)
    {
        var previous = provider == Postgres ? AuditInvestigationIndexes.PostgresPlatformDelivery : AuditInvestigationIndexes.SqlPlatformDelivery;
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, target: previous);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var (app, policy) = Register(db);
        await db.SaveChangesAsync(token);
        var clock = new Clock();
        using var worker = Processor(fixture, clock);
        Assert.False(await worker.PollAsync(token));
        await fixture.MigrateAsync(null);
        Assert.Empty(await db.Set<ConfigurationJob>().ToArrayAsync(token));
        await fixture.MigrateAsync(previous);
        await fixture.MigrateAsync(null);
        Assert.False(await worker.PollAsync(token));
        var issues = await IssuesAsync(db, token);
        Assert.Equal(Rules, issues.Count);
        Assert.All(issues.Values, row => Assert.Equal(policy.ApplicationId, row.ApplicationId));
        await RequireCorrectionAsync(fixture, db, app, clock, worker);
        await RequireRecurrenceAsync(fixture, db, app, clock, worker);
        await RequireCleanAsync(fixture, db, app, policy, clock);
        await RequireRetiredAsync(fixture, db, policy, clock);
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(previous));
        Assert.Equal(Rules, (await IssuesAsync(db, token)).Count);
        await RequireIdentifiersAsync(fixture, db, clock);
    }

    /// <summary>Resolving the last open rule must not depend on a nonempty diagnostic report.</summary>
    private static async Task RequireCleanAsync(ManagedSchemaFixture fixture, PlatformDbContext db,
        OpenIddictEntityFrameworkCoreApplication app, ApplicationPolicy policy, Clock clock)
    {
        app.RedirectUris = Callback;
        app.Requirements = Requirement;
        app.Permissions = null;
        app.Settings = null;
        policy.CredentialExpiresAt = Future;
        await db.SaveChangesAsync(fixture.Token);
        clock.NowSeconds += Hour;
        using var worker = Processor(fixture, clock);
        Assert.False(await worker.PollAsync(fixture.Token));
        var issues = await IssuesAsync(db, fixture.Token);
        Assert.Equal(Rules, issues.Count);
        Assert.All(issues.Values, issue => Assert.Equal(clock.NowSeconds, issue.ResolvedAt));
        Assert.Equal(clock.NowSeconds, (await db.Set<ConfigurationJob>().AsNoTracking().SingleAsync(fixture.Token)).CompletedAt);
    }

    /// <summary>Retirement fences an active evaluation. Cleanup waits until expiry and preserves issue state.</summary>
    private static async Task RequireRetiredAsync(ManagedSchemaFixture fixture, PlatformDbContext db, ApplicationPolicy policy, Clock clock)
    {
        var token = fixture.Token;
        using var worker = Processor(fixture, clock);
        var resolution = clock.NowSeconds;
        clock.NowSeconds += Hour;
        var claim = await ClaimAsync(fixture, policy.ApplicationId, clock.NowSeconds);
        Assert.NotNull(claim);
        policy.Enabled = false;
        policy.Retired = true;
        await db.SaveChangesAsync(token);
        Assert.False(await RunAsync(fixture, claim, clock));
        clock.NowSeconds += Lease - 1;
        Assert.False(await worker.PollAsync(token));
        Assert.Single(await db.Set<ConfigurationJob>().AsNoTracking().ToArrayAsync(token));
        clock.NowSeconds++;
        Assert.False(await worker.PollAsync(token));
        Assert.Empty(await db.Set<ConfigurationJob>().ToArrayAsync(token));
        Assert.All((await IssuesAsync(db, token)).Values, issue => Assert.Equal(resolution, issue.ResolvedAt));
    }

    /// <summary>Do not copy untrusted policy identifiers or reconcile an alias returned by provider padding semantics.</summary>
    private static async Task RequireIdentifiersAsync(ManagedSchemaFixture fixture, PlatformDbContext db, Clock clock)
    {
        var token = fixture.Token;
        db.Add(ManagedSchemaRows.Policy());
        var (_, other) = Register(db);
        var padded = other.ApplicationId + ' ';
        db.Add(ConfigurationIssue.Open(padded, RegistrationCheck.RedirectRule, Now));
        await db.SaveChangesAsync(token);
        using var worker = Processor(fixture, clock);
        Assert.False(await worker.PollAsync(token));
        Assert.Equal(other.ApplicationId, (await db.Set<ConfigurationJob>().AsNoTracking().SingleAsync(token)).ApplicationId);
        var issues = await db.Set<ConfigurationIssue>().AsNoTracking().ToArrayAsync(token);
        Assert.Equal(Now, Assert.Single(issues, issue => issue.ApplicationId == padded).LastSeenAt);
    }

    /// <summary>Malformed native data cannot close any issue. A repaired callback closes only redirect and leaves a changed lifetime reason open.</summary>
    private static async Task RequireCorrectionAsync(ManagedSchemaFixture fixture, PlatformDbContext db,
        OpenIddictEntityFrameworkCoreApplication app, Clock clock, ConfigurationWorker worker)
    {
        var token = fixture.Token;
        clock.NowSeconds += Hour;
        app.RedirectUris = Callback;
        app.Settings = Broken;
        await db.SaveChangesAsync(token);
        Assert.False(await worker.PollAsync(token));
        Assert.All((await IssuesAsync(db, token)).Values, row =>
        {
            Assert.Null(row.ResolvedAt);
            Assert.Equal(Now, row.LastSeenAt);
        });
        app.Settings = Invalid;
        await db.SaveChangesAsync(token);
        clock.NowSeconds += Lease - 1;
        Assert.False(await worker.PollAsync(token));
        Assert.Null((await IssuesAsync(db, token))[ConfigurationRule.Redirect].ResolvedAt);
        clock.NowSeconds++;
        Assert.False(await worker.PollAsync(token));
        var issues = await IssuesAsync(db, token);
        Assert.Equal(Rules, issues.Count);
        Assert.Equal(clock.NowSeconds, issues[ConfigurationRule.Redirect].ResolvedAt);
        Assert.Equal(InvalidReason, issues[ConfigurationRule.Lifetime].Reason);
        Assert.All(issues.Values, issue => Assert.Equal(1, issue.Occurrences));
        Assert.Equal(0, (await db.Set<ConfigurationJob>().AsNoTracking().SingleAsync(token)).Attempts);
    }

    /// <summary>Restart with a fresh cursor and observe a recurrence without duplicating the historical episode.</summary>
    private static async Task RequireRecurrenceAsync(ManagedSchemaFixture fixture, PlatformDbContext db,
        OpenIddictEntityFrameworkCoreApplication app, Clock clock, ConfigurationWorker previous)
    {
        var token = fixture.Token;
        app.RedirectUris = null;
        await db.SaveChangesAsync(token);
        clock.NowSeconds += Hour;
        using var restarted = Processor(fixture, clock);
        Assert.False(await restarted.PollAsync(token));
        Assert.False(await previous.PollAsync(token));
        var issues = await IssuesAsync(db, token);
        var redirect = issues[ConfigurationRule.Redirect];
        Assert.Equal(Now, redirect.FirstSeenAt);
        Assert.Equal(clock.NowSeconds, redirect.OpenedAt);
        Assert.Equal(Second, redirect.Occurrences);
        Assert.Null(redirect.ResolvedAt);
        Assert.Equal(1, issues[ConfigurationRule.Expiry].Occurrences);
        Assert.Equal(clock.NowSeconds, issues[ConfigurationRule.Expiry].LastSeenAt);
    }

    /// <summary>Compete on first insert and takeover, expire after save, exercise the final cooldown and drain a page beyond the cursor.</summary>
    [Theory]
    [InlineData(Postgres, Traits = [Provider, Postgres])]
    [InlineData(Sql, Traits = [Provider, Sql])]
    public async Task Given_CompetingReplicas_When_ClaimsExpire_Then_OnlyTheLiveRevisionCanCommit(string provider)
    {
        var barrier = new Contender();
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider, configure: services =>
            services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(barrier)));
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var (app, policy) = Register(db);
        await db.SaveChangesAsync(token);
        var id = policy.ApplicationId;
        var first = await barrier.RaceAsync(fixture, id, Now);
        var prior = provider == Postgres ? AuditInvestigationIndexes.PostgresPlatformDelivery : AuditInvestigationIndexes.SqlPlatformDelivery;
        await Assert.ThrowsAnyAsync<DbException>(() => fixture.MigrateAsync(prior));
        await RequireCancellationAsync(fixture, first);
        Assert.Empty(await IssuesAsync(db, token));
        Assert.Null(await ClaimAsync(fixture, id, Now + Lease - 1));
        var next = await barrier.RaceAsync(fixture, id, Now + Lease);
        Assert.False(await RunAsync(fixture, first, new Clock()));
        Assert.False(await RunAsync(fixture, next, new LateClock(next.ClaimedAt)));
        Assert.Empty(await IssuesAsync(db, token));
        var last = await barrier.RaceAsync(fixture, id, next.ClaimedAt + Lease);
        Assert.Equal(Third, (await db.Set<ConfigurationJob>().AsNoTracking().SingleAsync(token)).Attempts);
        Assert.False(await RunAsync(fixture, last, new Clock(last.ClaimedAt + Lease)));
        Assert.Null(await ClaimAsync(fixture, id, last.ClaimedAt + Hour - 1));
        var clock = new Clock(last.ClaimedAt + Hour);
        var recovered = await barrier.RaceAsync(fixture, id, clock.NowSeconds);
        Assert.True(await RunAsync(fixture, recovered, clock));
        Assert.False(await RunAsync(fixture, recovered, clock));
        Assert.Equal(Rules, (await IssuesAsync(db, token)).Count);
        await RequirePagingAsync(fixture, db, clock, app);
    }

    /// <summary>A malformed application cannot starve its peers. No page handles more than the fixed bound.</summary>
    private static async Task RequirePagingAsync(ManagedSchemaFixture fixture, PlatformDbContext db, Clock clock,
        OpenIddictEntityFrameworkCoreApplication app)
    {
        var token = fixture.Token;
        clock.NowSeconds += Hour;
        app.Settings = Broken;
        for (var index = 0; index < Batch; index++)
        {
            Register(db);
        }
        await db.SaveChangesAsync(token);
        using var worker = Processor(fixture, clock);
        Assert.True(await worker.PollAsync(token));
        var jobs = db.Set<ConfigurationJob>().AsNoTracking();
        Assert.Equal(Batch, await jobs.CountAsync(job => job.ClaimedAt == clock.NowSeconds, token));
        Assert.False(await worker.PollAsync(token));
        Assert.Equal(Batch, await jobs.CountAsync(job => job.CompletedAt == clock.NowSeconds, token));
        Assert.Equal(1, (await jobs.SingleAsync(job => job.ApplicationId == app.Id, token)).Attempts);
        Assert.Equal((Batch + 1) * Rules, await db.Set<ConfigurationIssue>().CountAsync(token));
    }

    /// <summary>Signal shutdown after the database writes but before commit. The reservation remains durable.</summary>
    private static async Task RequireCancellationAsync(ManagedSchemaFixture fixture, EvaluationLease lease)
    {
        await using var scope = fixture.Scope();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(fixture.Token);
        var clock = new LateClock(lease.ClaimedAt, cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ConfigurationEvaluation.RunAsync(
            scope.ServiceProvider.GetRequiredService<PlatformDbContext>(), lease, clock, cancellation.Token));
    }

    private sealed class Contender : SaveChangesInterceptor
    {
        private Func<Task<EvaluationLease?>>? compete;
        private EvaluationLease? winner;

        /// <summary>Force a second context to win after the first has read the old state but before it saves.</summary>
        internal async Task<EvaluationLease> RaceAsync(ManagedSchemaFixture fixture, string id, long now)
        {
            winner = null;
            compete = () => ClaimAsync(fixture, id, now);
            Assert.Null(await ClaimAsync(fixture, id, now));
            Assert.NotNull(winner);
            return winner;
        }

        /// <summary>Disarm before calling the second context so only the first writer waits.</summary>
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref compete, null) is { } action)
            {
                winner = await action();
            }
            return result;
        }
    }

    /// <summary>Model a distinct process and dispose pending state before any subsequent operation.</summary>
    private static async Task<EvaluationLease?> ClaimAsync(ManagedSchemaFixture fixture, string id, long now)
    {
        await using var scope = fixture.Scope();
        return await ConfigurationEvaluation.ClaimAsync(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(), id, now, fixture.Token);
    }

    /// <summary>Never let a rejected tracked write escape its transaction or context.</summary>
    private static async Task<bool> RunAsync(ManagedSchemaFixture fixture, EvaluationLease lease, TimeProvider clock)
    {
        await using var scope = fixture.Scope();
        return await ConfigurationEvaluation.RunAsync(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(), lease, clock, fixture.Token);
    }

    /// <summary>Read all rule identities of the single application under test without tracking previous results.</summary>
    private static Task<Dictionary<ConfigurationRule, ConfigurationIssue>> IssuesAsync(PlatformDbContext db, CancellationToken token) =>
        db.Set<ConfigurationIssue>().AsNoTracking().ToDictionaryAsync(row => row.Rule, token);

    /// <summary>Use the actual hosted processor with a controlled clock.</summary>
    private static ConfigurationWorker Processor(ManagedSchemaFixture fixture, Clock clock) =>
        new(fixture.Services.GetRequiredService<IServiceScopeFactory>(), clock, NullLogger<ConfigurationWorker>.Instance);

    private sealed class Clock(long initial = Now) : TimeProvider
    {
        internal long NowSeconds { get; set; } = initial;

        /// <summary>Advance only at explicit scheduling boundaries.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(NowSeconds);
    }

    private sealed class LateClock(long initial, CancellationTokenSource? cancellation = null) : TimeProvider
    {
        private int reads;

        /// <summary>Expire just after saving but before commit to prove atomic rollback.</summary>
        public override DateTimeOffset GetUtcNow()
        {
            if (++reads == Third)
            {
                cancellation?.Cancel();
                return DateTimeOffset.FromUnixTimeSeconds(cancellation is null ? initial + Lease : initial);
            }
            return DateTimeOffset.FromUnixTimeSeconds(initial);
        }
    }
}
