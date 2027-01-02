using System.Runtime.CompilerServices;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Generate older synthetic audit history with real fixture identifiers and deterministic timestamp ties.</summary>
internal static class CapacityJournal
{
    internal const int PerApplication = 198, Batch = 25_000;
    internal const long End = 1_700_000_000;
    private const int Ties = 32;
    private const string Action = "ApplicationEdited", Actor = "User", Target = "Application", Outcome = "Accepted";
    private const string PostgreSql = "gen_random_uuid(), gen_random_uuid()";
    private const string SqlServer = "NEWID(), NEWID()";
    private const string Insert = """
        INSERT INTO platform."SecurityAuditIntent"
          ("Id","CorrelationId","Event","ActorType","ActorId","TargetType","TargetId","Outcome","OccurredAt")
        SELECT
        """;
    private const string PostgreSqlSeries = "generate_series({8},{9}) AS series(n)";
    private const string SqlServerSeries = "(SELECT value AS n FROM GENERATE_SERIES({8},{9})) AS series";
    private const string Series = "{series}";
    private const string Fields = """
        ,{0},{1},CONCAT({2},n % {3} + 1),{4},app."Id",{5},{6} - n / {7}
        FROM {series}
        JOIN platform."OpenIddictApplications" AS app
          ON app."ClientId" = CONCAT({10},RIGHT(CONCAT('00000',n % {11} + 1),5))
        """;

    /// <summary>Resolve native IDs inside each bounded insert. A missing target fails the write count.</summary>
    internal static async Task InsertAsync(PlatformDbContext database, int users, int applications, int start, int total, CancellationToken token)
    {
        var last = Math.Min(total, start + Batch) - 1;
        var identifiers = database.Database.IsNpgsql() ? PostgreSql : SqlServer;
        var series = database.Database.IsNpgsql() ? PostgreSqlSeries : SqlServerSeries;
        var sql = FormattableStringFactory.Create(Insert + Environment.NewLine + identifiers + Fields.Replace(Series, series, StringComparison.Ordinal),
            Action, Actor, CapacityUsers.Prefix, users, Target, Outcome, End, Ties, start, last, CapacityApplications.Prefix, applications);
        Assert.Equal(last - start + 1, await database.Database.ExecuteSqlAsync(sql, token));
    }

    /// <summary>Match actor and target frequencies using grouped counts so the million rows stay in the engine.</summary>
    internal static async Task<int> VerifyAsync(PlatformDbContext database, int users, string[] policies, CancellationToken token, bool historicalOnly = false)
    {
        var rows = database.Set<SecurityAuditIntent>().AsNoTracking();
        if (historicalOnly)
        {
            rows = rows.Where(row => row.OccurredAt <= End);
        }
        var total = await rows.CountAsync(token);
        Assert.Equal(policies.Length * PerApplication, total);
        Assert.False(await rows.AnyAsync(row => row.Id == Guid.Empty || row.CorrelationId == Guid.Empty || row.RelatedCorrelationId != null ||
            row.Event != Action || row.ActorType != Actor || row.ActorId == null || row.TargetType != Target ||
            row.TargetId == null || row.Outcome != Outcome, token));
        Assert.Equal(End, await rows.MaxAsync(row => row.OccurredAt, token));
        Assert.Equal(End - (total - 1) / Ties, await rows.MinAsync(row => row.OccurredAt, token));
        Assert.Equal(Ties, await rows.CountAsync(row => row.OccurredAt == End, token));
        var targets = await rows.GroupBy(row => row.TargetId!).Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Id, token);
        Assert.Equal(policies.Length, targets.Count);
        Assert.All(policies, id => Assert.Equal(PerApplication, targets[id].Count));
        var actors = await rows.GroupBy(row => row.ActorId!).Select(group => new { Id = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Id, token);
        Assert.Equal(users, actors.Count);
        for (var index = 1; index <= users; index++)
        {
            var id = FormattableString.Invariant($"{CapacityUsers.Prefix}{index}");
            Assert.Equal(total / users + (index <= total % users ? 1 : 0), actors[id].Count);
        }
        return total;
    }
}
