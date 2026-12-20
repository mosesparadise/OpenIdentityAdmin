using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility.ConfigurationHealthTests;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Check native ordinal seeks, same-issue filtering and schedule boundaries with actual migrated data.</summary>
public sealed class DashboardTests
{
    private const string Postgres = "PostgreSql", Sql = "SqlServer", Provider = "Provider";
    private const long Now = 1700000000, Lease = 90;
    private const int Size = 10, Remaining = 2, InterruptedPosition = 2, RunningPosition = 3;
    private const string State = "state", Rule = "rule", Cursor = "cursor", Target = "application";
    private const string Open = "open", Resolved = "resolved", Interrupted = "interrupted", Retired = "retired";
    private const string Running = "running", Pending = "unevaluated", Clean = "clean", Lifetime = "ExcessiveTokenLifetime";
    private const string Missing = "MissingPkce", Invalid = "InvalidTokenLifetime";

    /// <summary>Seek across a full window, then exercise each filter against the same deterministic evidence.</summary>
    [Theory]
    [InlineData(Postgres, Traits = [Provider, Postgres])]
    [InlineData(Sql, Traits = [Provider, Sql])]
    public async Task Given_MixedHealth_When_Reading_Then_PagesAndFiltersAreExact(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var ids = Seed(db);
        await db.SaveChangesAsync(fixture.Token);
        var first = await ReadAsync(db, fixture.Token);
        Assert.Equal(Size, first.Items.Count);
        var last = await ReadAsync(db, fixture.Token, cursor: Assert.IsType<string>(first.NextCursor));
        Assert.Equal(Remaining, last.Items.Count);
        Assert.Null(last.NextCursor);
        Assert.Equal(ids.Order(StringComparer.Ordinal), first.Items.Concat(last.Items).Select(item => item.ApplicationId));
        var item = Assert.Single((await ReadAsync(db, fixture.Token, target: ids[0])).Items);
        Assert.Equal(Remaining, item.Issues.Count);
        Assert.Contains(item.Issues, issue => issue.Reason == Invalid && issue.ResolvedAt is null);
        Assert.Equal(ids[0], Assert.Single((await ReadAsync(db, fixture.Token, Open, Lifetime)).Items).ApplicationId);
        Assert.Empty((await ReadAsync(db, fixture.Token, Open, Missing)).Items);
        Assert.Equal(ids[0], Assert.Single((await ReadAsync(db, fixture.Token, Resolved, Missing)).Items).ApplicationId);
        Assert.Empty((await ReadAsync(db, fixture.Token, Resolved, Lifetime)).Items);
        Assert.Equal(ids[1], Assert.Single((await ReadAsync(db, fixture.Token, Clean)).Items).ApplicationId);
        Assert.Equal(ids[^1], Assert.Single((await ReadAsync(db, fixture.Token, Retired)).Items).ApplicationId);
        Assert.Equal(ids[^InterruptedPosition], Assert.Single((await ReadAsync(db, fixture.Token, Interrupted)).Items).ApplicationId);
        Assert.Equal(ids[^RunningPosition], Assert.Single((await ReadAsync(db, fixture.Token, Running)).Items).ApplicationId);
        Assert.Contains((await ReadAsync(db, fixture.Token, Pending)).Items, row => row.ApplicationId == ids[^InterruptedPosition]);
        await RequireRollbackAsync(db, ids, fixture.Token);
        await RequireWorkerRaceAsync(fixture, db, ids[Remaining]);
    }

    /// <summary>Use unrelated random native identifiers so ordering cannot depend on insertion order.</summary>
    private static string[] Seed(PlatformDbContext db)
    {
        var policies = Enumerable.Range(0, Size + Remaining).Select(_ => Register(db).Policy).ToArray();
        policies[^1].Enabled = false;
        policies[^1].Retired = true;
        var ids = policies.Select(policy => policy.ApplicationId).ToArray();
        var resolved = ConfigurationIssue.Open(ids[0], Missing, Now);
        resolved.Observe(null, Now);
        db.AddRange(resolved, ConfigurationIssue.Open(ids[0], Invalid, Now));
        foreach (var id in ids.Take(Remaining))
        {
            var job = db.Add(new ConfigurationJob { ApplicationId = id }).Entity;
            job.Complete(job.Claim(Now)!, Now);
        }
        db.Add(new ConfigurationJob { ApplicationId = ids[^InterruptedPosition] }).Entity.Claim(Now - Lease);
        db.Add(new ConfigurationJob { ApplicationId = ids[^RunningPosition] }).Entity.Claim(Now - Lease + 1);
        return ids;
    }

    /// <summary>Use the public parser for every seek and selection.</summary>
    private static Task<DashboardPage> ReadAsync(PlatformDbContext db, CancellationToken token,
        string? state = null, string? rule = null, string? cursor = null, string? target = null)
    {
        var filters = new Dictionary<string, string?> { [State] = state, [Rule] = rule, [Cursor] = cursor, [Target] = target };
        var query = DashboardQuery.Parse(filters.Where(pair => pair.Value is not null)
            .Select(pair => new KeyValuePair<string, string[]>(pair.Key, [pair.Value!])));
        return DashboardReader.ReadAsync(db, query!, Now, DateTimeOffset.MaxValue, token);
    }

    /// <summary>A new evaluation is provisional even after a save. Only the caller may commit a complete transaction.</summary>
    private static async Task RequireRollbackAsync(PlatformDbContext db, string[] ids, CancellationToken token)
    {
        var request = new EvaluationRequest(ids[1], Guid.Empty);
        var clock = TimeProvider.System;
        await Assert.ThrowsAsync<InvalidOperationException>(() => ConfigurationEvaluation.StageAsync(db, request, clock, token));
        await using (var transaction = await db.Database.BeginTransactionAsync(token))
        {
            Assert.Equal(EvaluationOutcome.Stale, await ConfigurationEvaluation.StageAsync(db, request, clock, token));
            var retired = new EvaluationRequest(ids[^1], Guid.Empty);
            Assert.Equal(EvaluationOutcome.Unavailable, await ConfigurationEvaluation.StageAsync(db, retired, clock, token));
            request = new(ids[Remaining], Guid.Empty);
            Assert.Equal(EvaluationOutcome.Staged, await ConfigurationEvaluation.StageAsync(db, request, clock, token));
            Assert.True(await db.SaveChangesAsync(token) > 0);
            Assert.True(await db.Set<ConfigurationIssue>().AnyAsync(row => row.ApplicationId == request.ApplicationId, token));
            await transaction.RollbackAsync(token);
        }
        db.ChangeTracker.Clear();
        Assert.False(await db.Set<ConfigurationJob>().AnyAsync(row => row.ApplicationId == request.ApplicationId, token));
        Assert.False(await db.Set<ConfigurationIssue>().AnyAsync(row => row.ApplicationId == request.ApplicationId, token));
    }

    /// <summary>A worker wins the first insert after the operator staged a check. The failed save must leave only the worker lease.</summary>
    private static async Task RequireWorkerRaceAsync(ManagedSchemaFixture fixture, PlatformDbContext db, string id)
    {
        const string actor = "c9248c61-f011-4cc0-a884-4ce2a24a00bb";
        var token = fixture.Token;
        var request = new EvaluationRequest(id, Guid.Empty);
        await using (var transaction = await db.Database.BeginTransactionAsync(token))
        {
            Assert.Equal(EvaluationOutcome.Staged, await ConfigurationEvaluation.StageAsync(db, request, TimeProvider.System, token));
            await using var other = fixture.Scope();
            var worker = other.ServiceProvider.GetRequiredService<PlatformDbContext>();
            Assert.NotNull(await ConfigurationEvaluation.ClaimAsync(worker, id, Now, token));
            await Assert.ThrowsAnyAsync<DbUpdateException>(() => EvaluationAudit.SaveAsync(db, request, actor, token));
            await transaction.RollbackAsync(token);
        }
        db.ChangeTracker.Clear();
        var job = await db.Set<ConfigurationJob>().SingleAsync(row => row.ApplicationId == id, token);
        Assert.Null(job.CompletedAt);
        Assert.Equal(1, job.Attempts);
        Assert.False(await db.Set<ConfigurationIssue>().AnyAsync(row => row.ApplicationId == id, token));
        Assert.False(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.TargetId == id, token));
    }
}
