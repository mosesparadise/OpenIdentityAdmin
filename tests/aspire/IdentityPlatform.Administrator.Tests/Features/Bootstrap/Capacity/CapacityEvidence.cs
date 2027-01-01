using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Report only bounded storage, cardinality and read observations from a verified synthetic fixture.</summary>
internal static class CapacityEvidence
{
    private const string Marker = "CAPACITY_DATASET ";
    private const int Size = ApplicationListQuery.DefaultSize;
    private static readonly DateTimeOffset Instant = DateTimeOffset.FromUnixTimeSeconds(CapacityJournal.End);
    private static readonly string[] Tables = ["AspNetUsers", "OpenIddictApplications", "ApplicationPolicy", "OpenIddictTokens", "SecurityAuditIntent"];
    private const string PostgreSql = """
        SELECT relname, pg_total_relation_size(oid)
        FROM pg_class WHERE relnamespace = 'platform'::regnamespace AND relkind = 'r'
        """;
    private const string SqlServer = """
        SELECT t.name, SUM(p.used_page_count) * 8192
        FROM sys.tables t JOIN sys.dm_db_partition_stats p ON p.object_id = t.object_id
        WHERE t.schema_id = SCHEMA_ID('platform') GROUP BY t.name
        """;

    /// <summary>Separate privileged metadata inspection and plan replay from the runtime connection and timings.</summary>
    internal static async Task RecordAsync(BootstrapDatabase lease, int applications, ITestOutputHelper output, CancellationToken token)
    {
        await using var metadata = lease.Administrator.CreateAsyncScope();
        var admin = metadata.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await admin.Database.OpenConnectionAsync(token);
        var observer = admin.Database.GetDbConnection();
        var postgres = admin.Database.IsNpgsql();
        var bytes = await StorageAsync(observer, postgres, token);
        var capture = new CapacityCommand();
        await using var runtime = lease.WithInterceptor(capture);
        await using var scope = runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.Database.OpenConnectionAsync(token);
        var probe = new CapacityStorageProbe(observer, postgres);
        var (reads, resources) = await CapacityResources.ObserveAsync(
            () => ReadsAsync(db, capture, applications, token), probe.ReadAsync, token);
        Assert.True(resources.Complete);
        var plans = await capture.PlansAsync(observer, postgres, token);
        var budget = await CapacityBudget.RecordAsync(lease, admin, probe, applications, token);
        var rows = await CountsAsync(lease, token);
        var engine = (observer is NpgsqlConnection pg ? pg.PostgreSqlVersion : Version.Parse(observer.ServerVersion)).ToString();
        var migrations = (await admin.Database.GetAppliedMigrationsAsync(token)).Count();
        Assert.True(migrations > 0);
        output.WriteLine(Marker + JsonSerializer.Serialize(new
        {
            engine,
            migrations,
            rows,
            bytes,
            reads.firstPage,
            reads.finalPage,
            reads.journal,
            resources,
            plans,
            budget
        }));
    }

    /// <summary>Keep metadata collection and plan replay outside the measured read interval.</summary>
    private static async Task<(double firstPage, double finalPage, double journal)> ReadsAsync(
        PlatformDbContext db, CapacityCommand capture, int applications, CancellationToken token)
    {
        var last = (applications - 1) / Size + 1;
        var firstPage = await CatalogueAsync(db, capture, 1, applications, token);
        var finalPage = await CatalogueAsync(db, capture, last, applications, token);
        var journal = await JournalAsync(db, capture, token);
        return (firstPage, finalPage, journal);
    }

    /// <summary>Count the five logical populations separately from allocation and query observations.</summary>
    private static async Task<object> CountsAsync(BootstrapDatabase lease, CancellationToken token)
    {
        await using var counts = lease.Runtime.CreateAsyncScope();
        var database = counts.ServiceProvider.GetRequiredService<PlatformDbContext>();
        return new
        {
            Users = await database.Users.CountAsync(token),
            Applications = await database.Set<OpenIddictEntityFrameworkCoreApplication>().CountAsync(token),
            Policies = await database.Set<ApplicationPolicy>().CountAsync(token),
            Tokens = await database.Set<OpenIddictEntityFrameworkCoreToken>().CountAsync(token),
            Events = await database.Set<SecurityAuditIntent>().CountAsync(token)
        };
    }

    /// <summary>Require one positive table and index allocation for every fixture relation, excluding logs and unrelated tables.</summary>
    private static async Task<Dictionary<string, long>> StorageAsync(DbConnection observer, bool postgres, CancellationToken token)
    {
        await using var command = observer.CreateCommand();
        command.CommandText = postgres ? PostgreSql : SqlServer;
        await using var reader = await command.ExecuteReaderAsync(token);
        var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
        while (await reader.ReadAsync(token))
        {
            var table = reader.GetString(0);
            if (Tables.Contains(table, StringComparer.Ordinal))
            {
                var bytes = reader.GetInt64(1);
                Assert.True(bytes > 0);
                sizes.Add(table, bytes);
            }
        }
        Assert.Equal(Tables.Length, sizes.Count);
        return sizes;
    }

    /// <summary>Validate each projected client ID and the lookahead row for a single measured native page.</summary>
    private static async Task<double> CatalogueAsync(PlatformDbContext db, CapacityCommand capture, int page, int total, CancellationToken token)
    {
        var query = ApplicationListQuery.Parse([new(ApplicationListQuery.PageParameter, [page.ToString(CultureInfo.InvariantCulture)])])!;
        var start = Stopwatch.GetTimestamp();
        var result = await ApplicationListReader.ReadAsync(db, query, Instant, token);
        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var offset = (page - 1) * Size;
        Assert.Equal(Enumerable.Range(offset + 1, Math.Min(total - offset, Size)).Select(CapacityApplications.ClientId),
            result.Items.Select(item => item.ClientId));
        Assert.Equal(total > offset + Size, result.HasNextPage);
        capture.ExpectRows(Math.Min(total - offset, Size + 1));
        return elapsed;
    }

    /// <summary>Probe the journal ordering and lookahead within the newest timestamp tie without projecting any entries.</summary>
    private static async Task<double> JournalAsync(PlatformDbContext db, CapacityCommand capture, CancellationToken token)
    {
        var until = Instant.ToUnixTimeSeconds() + 1;
        var from = until - (long)TimeSpan.FromDays(1).TotalSeconds;
        var start = Stopwatch.GetTimestamp();
        var rows = await db.Set<SecurityAuditIntent>().AsNoTracking()
            .Where(row => row.OccurredAt >= from && row.OccurredAt < until)
            .OrderByDescending(row => row.OccurredAt).ThenByDescending(row => row.Id)
            .Take(Size + 1).ToListAsync(token);
        var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        Assert.Equal(Size + 1, rows.Count);
        Assert.All(rows, row => Assert.Equal(CapacityJournal.End, row.OccurredAt));
        Assert.Equal(Size + 1, rows.Select(row => row.CorrelationId).Distinct().Count());
        capture.ExpectRows(Size + 1);
        return elapsed;
    }
}
