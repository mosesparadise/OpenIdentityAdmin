using System.Diagnostics;
using System.Globalization;
using IdentityPlatform.Admin.Api.Features.Audit;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility.AuditWorkloadData;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Time the API's native read and projection only. Validate the results outside each measured interval.</summary>
internal static class AuditWorkloadReads
{
    private const int Size = 25, Readers = 4, HistorySeconds = 3, ComparedPages = 2;
    private static readonly DateTimeOffset Instant = DateTimeOffset.FromUnixTimeSeconds(Now);
    private static readonly DateTimeOffset Expiry = Instant.AddMinutes(1);

    /// <summary>Build a real cursor in a timestamp tie. Test the newest and oldest windows, and the indexed actor filter.</summary>
    internal static async Task<object> MeasureAsync(ManagedSchemaFixture fixture, int samples)
    {
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        var first = AuditQuery.Parse(new Dictionary<string, string[]> { [AuditQuery.PageSize] = [Size.ToString(CultureInfo.InvariantCulture)] })!;
        var page = await AuditReader.ReadAsync(db, first, Instant, Expiry, token);
        Assert.NotNull(page.NextCursor);
        var next = first.Continue(page.NextCursor)!;
        var filter = first with
        {
            Actor = Actor
        };
        var oldest = await db.Set<SecurityAuditIntent>().MinAsync(row => row.OccurredAt, token);
        var history = first with
        {
            From = oldest,
            Until = oldest + HistorySeconds
        };
        var keys = await db.Set<SecurityAuditIntent>().AsNoTracking().OrderByDescending(row => row.OccurredAt)
            .ThenByDescending(row => row.Id).Select(row => row.CorrelationId).Take(Size * ComparedPages).ToArrayAsync(token);
        var expected = keys.Select(AuditRules.Correlation).ToArray();
        Assert.Equal(expected.Take(Size), page.Items.Select(item => item.Correlation));
        var continuation = await AuditReader.ReadAsync(db, next, Instant, Expiry, token);
        Assert.Equal(expected.Skip(Size), continuation.Items.Select(item => item.Correlation));
        Assert.Equal(page.Items[^1].OccurredAt, continuation.Items[0].OccurredAt);
        var recent = await MeasureGroupAsync(fixture, first, samples);
        var seek = await MeasureGroupAsync(fixture, next, samples);
        var actor = await MeasureGroupAsync(fixture, filter, samples);
        var oldestWindow = await MeasureGroupAsync(fixture, history, samples);
        var concurrent = await MeasureGroupAsync(fixture, first, samples, Readers);
        return new
        {
            recent,
            seek,
            actor,
            oldestWindow,
            concurrent
        };
    }

    /// <summary>Prepare every independent context before timing the same number of validated completions at each concurrency.</summary>
    private static async Task<object> MeasureGroupAsync(ManagedSchemaFixture fixture, AuditQuery query, int samples, int clients = 1)
    {
        Assert.Equal(0, samples % clients);
        var scopes = new List<AsyncServiceScope>();
        var readers = new List<(PlatformDbContext Db, AuditPage Page)>();
        try
        {
            for (var index = 0; index < clients; index++)
            {
                var scope = fixture.Scope();
                scopes.Add(scope);
                var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                readers.Add((db, await WarmAsync(db, query, fixture.Token)));
            }
            var timer = Stopwatch.StartNew();
            var results = await Task.WhenAll(readers.Select(reader =>
                SampleAsync(reader.Db, query, reader.Page, samples / clients, fixture.Token)));
            timer.Stop();
            var samplesMs = results.SelectMany(row => row).ToArray();
            Assert.Equal(samples, samplesMs.Length);
            return new
            {
                clients,
                elapsedMs = timer.Elapsed.TotalMilliseconds,
                samplesMs
            };
        }
        finally
        {
            foreach (var scope in scopes)
            {
                await scope.DisposeAsync();
            }
        }
    }

    /// <summary>Confirm the requested history bounds and keys independently of the returned page before timing.</summary>
    private static async Task<AuditPage> WarmAsync(PlatformDbContext db, AuditQuery query, CancellationToken token)
    {
        var baseline = await AuditReader.ReadAsync(db, query, Instant, Expiry, token);
        Assert.Equal(Size, baseline.Items.Count);
        Assert.NotNull(baseline.NextCursor);
        if (query.From is { } from && query.Until is { } until)
        {
            Assert.Equal(from, baseline.From.ToUnixTimeSeconds());
            Assert.Equal(until, baseline.Until.ToUnixTimeSeconds());
            if (query.Last is null)
            {
                var keys = await db.Set<SecurityAuditIntent>().Where(row => row.OccurredAt >= from && row.OccurredAt < until)
                    .OrderByDescending(row => row.OccurredAt).ThenByDescending(row => row.Id)
                    .Select(row => row.CorrelationId).Take(Size).ToArrayAsync(token);
                Assert.Equal(keys.Select(AuditRules.Correlation), baseline.Items.Select(item => item.Correlation));
            }
        }
        Assert.All(baseline.Items, item =>
        {
            Assert.True(item.OccurredAt >= baseline.From && item.OccurredAt < baseline.Until);
            if (query.Actor is not null)
            {
                Assert.Equal(Actor, item.ActorId);
            }
        });
        return baseline;
    }

    /// <summary>Measure native query and projection, then verify each completed response outside its latency interval.</summary>
    private static async Task<double[]> SampleAsync(PlatformDbContext db, AuditQuery query, AuditPage baseline, int count, CancellationToken token)
    {
        var samples = new double[count];
        for (var index = 0; index < count; index++)
        {
            var timer = Stopwatch.StartNew();
            var result = await AuditReader.ReadAsync(db, query, Instant, Expiry, token);
            samples[index] = timer.Elapsed.TotalMilliseconds;
            Assert.Equal(baseline.Items, result.Items);
            Assert.Equal(baseline.NextCursor, result.NextCursor);
        }
        return samples;
    }
}
