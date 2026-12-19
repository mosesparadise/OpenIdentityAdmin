using System.Runtime.CompilerServices;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Keep the live backlog small enough to exercise actual durable writes and extend only the read corpus.</summary>
internal static class AuditWorkloadData
{
    internal const long Now = 1700000000;
    internal const int Ties = 32, ActorStride = 4;
    internal const string Actor = "10000000-0000-0000-0000-000000000001";
    private const string User = "User", Event = "UserCreated", Outcome = "Accepted", Canary = "private-workload-canary";
    private const int DigestLength = 64, Chunk = 25000;
    private static readonly string Digest = new('A', DigestLength);

    /// <summary>Share keys across journal namespaces. Force timestamp ties across page boundaries and a frequent actor.</summary>
    internal static async Task SeedAsync(PlatformDbContext db, AdminSessionDbContext sessions, int platform, int session, CancellationToken token)
    {
        for (var index = 0; index < platform; index++)
        {
            var row = new SecurityAuditIntent
            {
                Event = Event,
                ActorType = User,
                ActorId = index % ActorStride == 0 ? Actor : Guid.NewGuid().ToString(),
                TargetType = User,
                TargetId = Guid.NewGuid().ToString(),
                Outcome = Outcome,
                OccurredAt = Now - index / Ties
            };
            db.Add(row);
            if (index < session)
            {
                AddSessions(sessions, row);
            }
        }
        await db.SaveChangesAsync(token);
        await sessions.SaveChangesAsync(token);
        db.ChangeTracker.Clear();
        sessions.ChangeTracker.Clear();
    }

    /// <summary>Retain synthetic private fields in storage only. Identical keys must still produce separate documents.</summary>
    private static void AddSessions(AdminSessionDbContext sessions, SecurityAuditIntent row)
    {
        var ticks = DateTimeOffset.FromUnixTimeSeconds(row.OccurredAt).UtcTicks;
        sessions.Add(new BrowserSessionAudit
        {
            Id = row.Id,
            Generation = 1,
            OccurredAt = ticks,
            CorrelationId = row.CorrelationId,
            Operation = BrowserMutation.Establish,
            Subject = Canary,
            SourceSession = Canary
        });
        sessions.Add(new AdminSessionAudit
        {
            Id = row.Id,
            Digest = Digest,
            Revision = 1,
            OccurredAt = ticks,
            CorrelationId = row.CorrelationId,
            Operation = SessionMutation.Renew,
            Outcome = SessionMutationOutcome.Committed
        });
    }

    /// <summary>Generate older audit rows in bounded transactions on the migrated test database after the stable file drill.</summary>
    internal static async Task<double> ExtendAsync(PlatformDbContext db, int existing, int total, CancellationToken token)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        for (var start = existing; start < total; start += Chunk)
        {
            var end = Math.Min(start + Chunk, total) - 1;
            var template = db.Database.IsNpgsql() ? PostgreSqlHistory : SqlServerHistory;
            var sql = FormattableStringFactory.Create(template, Now, Ties, start, end);
            Assert.Equal(end - start + 1, await db.Database.ExecuteSqlAsync(sql, token));
        }
        Assert.Equal(total, await db.Set<SecurityAuditIntent>().CountAsync(token));
        return elapsed.Elapsed.TotalMilliseconds;
    }

    /// <summary>Use engine-native generation to avoid tracking historical entities or logging bulk payloads.</summary>
    private const string PostgreSqlHistory = """
        INSERT INTO platform."SecurityAuditIntent"
          ("Id","CorrelationId","Event","ActorType","ActorId","TargetType","TargetId","Outcome","OccurredAt")
        SELECT gen_random_uuid(),gen_random_uuid(),'ApplicationEdited','User',
          '20000000-0000-0000-0000-' || lpad((n % 100000)::text,12,'0'),'Application',
          '30000000-0000-0000-0000-' || lpad((n % 5000)::text,12,'0'),'Accepted',{0} - n / {1}
        FROM generate_series({2},{3}) AS g(n)
        """;

    /// <summary>Use SQL Server 2022 series generation with the same reference cardinalities and timestamp buckets.</summary>
    private const string SqlServerHistory = """
        INSERT INTO platform.SecurityAuditIntent
          (Id,CorrelationId,Event,ActorType,ActorId,TargetType,TargetId,Outcome,OccurredAt)
        SELECT NEWID(),NEWID(),'ApplicationEdited','User',
          CONCAT('20000000-0000-0000-0000-',RIGHT(CONCAT('000000000000',value % 100000),12)),'Application',
          CONCAT('30000000-0000-0000-0000-',RIGHT(CONCAT('000000000000',value % 5000),12)),'Accepted',{0} - value / {1}
        FROM GENERATE_SERIES({2},{3})
        """;
}
