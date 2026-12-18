using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.Audit;

/// <summary>Projects a single authorized page from the durable platform intent journal.</summary>
internal static class AuditReader
{
    private const string Domain = "platform-audit-correlation-v1/";
    private const string EndMarker = "|", Space = " ";

    /// <summary>Freeze the default interval and keep GUID ordering and the corresponding seek on the same database provider.</summary>
    internal static async Task<AuditPage> ReadAsync(PlatformDbContext db, AuditQuery query, DateTimeOffset now, DateTimeOffset expiry, CancellationToken token)
    {
        var until = query.Until ?? checked(now.ToUnixTimeSeconds() + 1);
        var from = query.From ?? Math.Max(0, until - (long)TimeSpan.FromDays(AuditQuery.DefaultDays).TotalSeconds);
        var source = Filter(db, query).Where(row => row.OccurredAt >= from && row.OccurredAt < until);
        if (query.Last is { } boundary)
        {
            source = source.Where(row => row.OccurredAt < boundary || row.OccurredAt == boundary && row.Id.CompareTo(query.Id) < 0);
        }
        var rows = await source.OrderByDescending(row => row.OccurredAt).ThenByDescending(row => row.Id)
            .Take(query.Size + 1).ToListAsync(token);
        var items = rows.Take(query.Size).Select(Project).ToArray();
        var next = rows.Count > query.Size ? query.Position(from, until, rows[query.Size - 1].OccurredAt, rows[query.Size - 1].Id) : null;
        return new(items, DateTimeOffset.FromUnixTimeSeconds(from), DateTimeOffset.FromUnixTimeSeconds(until), query.Size, next, expiry);
    }

    /// <summary>Match only displayable object types. The suffix prevents SQL Server from treating trailing spaces as equal.</summary>
    private static IQueryable<SecurityAuditIntent> Filter(PlatformDbContext db, AuditQuery query)
    {
        var source = db.Set<SecurityAuditIntent>().AsNoTracking();
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        if (query.Actor is { } actor)
        {
            source = source.Where(row => row.ActorId == actor && !row.ActorType.EndsWith(Space) && AuditRules.IdentifiedActors.Contains(
                collation == null ? row.ActorType : EF.Functions.Collate(row.ActorType, collation)) &&
                (collation == null || EF.Functions.Collate(row.ActorId! + EndMarker, collation) == actor + EndMarker));
        }
        if (query.Target is { } target)
        {
            source = source.Where(row => row.TargetId == target && !row.TargetType.EndsWith(Space) && AuditRules.IdentifiedTargets.Contains(
                collation == null ? row.TargetType : EF.Functions.Collate(row.TargetType, collation)) &&
                (collation == null || EF.Functions.Collate(row.TargetId! + EndMarker, collation) == target + EndMarker));
        }
        if (query.Action is { } action)
        {
            source = source.Where(row => collation == null ? row.Event == action :
                EF.Functions.Collate(row.Event + EndMarker, collation) == action + EndMarker);
        }
        if (query.Outcome is { } outcome)
        {
            source = source.Where(row => collation == null ? row.Outcome == outcome :
                EF.Functions.Collate(row.Outcome + EndMarker, collation) == outcome + EndMarker);
        }
        return source;
    }

    /// <summary>Never expose the source selector, digest, client name, unreviewed label or action-specific payload.</summary>
    private static AuditEntry Project(SecurityAuditIntent row) => new(DateTimeOffset.FromUnixTimeSeconds(row.OccurredAt),
        AuditRules.Actions.Contains(row.Event) ? row.Event : AuditRules.Withheld,
        AuditRules.Outcomes.Contains(row.Outcome) ? row.Outcome : AuditRules.Withheld,
        AuditRules.Actors.Contains(row.ActorType) ? row.ActorType : AuditRules.Withheld,
        AuditRules.IdentifiedActors.Contains(row.ActorType) && AuditRules.Identifier(row.ActorId) ? row.ActorId : null,
        AuditRules.Targets.Contains(row.TargetType) ? row.TargetType : AuditRules.Withheld,
        AuditRules.IdentifiedTargets.Contains(row.TargetType) && AuditRules.Identifier(row.TargetId) ? row.TargetId : null,
        Reference(row.CorrelationId), row.RelatedCorrelationId is { } related ? Reference(related) : null);

    /// <summary>Preserve correlation across related events without publishing private recovery or registration selectors.</summary>
    private static string Reference(Guid id) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Domain + id)));
}
