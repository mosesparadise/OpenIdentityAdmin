using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore;
using static IdentityPlatform.Core.Features.Audit.SessionAuditRules;

namespace IdentityPlatform.Admin.Bff.Features.Audit;

/// <summary>Read only the requested BFF journal between two live platform authorization checks.</summary>
internal static class SessionAuditReader
{
    private const string Actor = "unattributed", BrowserTarget = "browser-session", TicketTarget = "session-ticket";
    private static readonly Dictionary<BrowserMutation, string> BrowserActions = new()
    {
        [BrowserMutation.Start] = Started,
        [BrowserMutation.Reserve] = Reserved,
        [BrowserMutation.Establish] = Established,
        [BrowserMutation.Deny] = Denied,
        [BrowserMutation.Logout] = Logout,
        [BrowserMutation.RemotePending] = Pending,
        [BrowserMutation.Return] = Returned
    };
    private static readonly Dictionary<SessionMutation, string> TicketActions = new()
    {
        [SessionMutation.Create] = Created,
        [SessionMutation.Renew] = Renewed,
        [SessionMutation.Revoke] = Revoked
    };

    /// <summary>Project only seek keys, operation and correlation material in SQL.</summary>
    private sealed class Row<T>
    {
        public Guid Id
        {
            get; init;
        }
        public long OccurredAt
        {
            get; init;
        }
        public T Operation { get; init; } = default!;
        public Guid Correlation
        {
            get; init;
        }
        public Guid? Related
        {
            get; init;
        }
    }

    /// <summary>Honor both permission deadlines. The outer directory proxy also checks the original browser generation.</summary>
    internal static async Task<AuditPage> ReadAsync(IServiceProvider services, ApplicationProxyTransport transport,
        BrowserAccessCredential access, AuditQuery query, CancellationToken token)
    {
        var clock = services.GetRequiredService<TimeProvider>();
        var initial = await transport.ReadSessionAuditAccessAsync(access, token);
        var now = clock.GetUtcNow();
        if (initial.ExpiresAt.Offset != TimeSpan.Zero || initial.ExpiresAt <= now)
        {
            throw new InvalidDataException();
        }
        var db = services.GetRequiredService<AdminSessionDbContext>();
        var page = query.Journal == Browser
            ? await PageAsync(TransitionsQuery(db, query), BrowserActions, BrowserTarget, query, now, initial.ExpiresAt, token)
            : await PageAsync(MutationsQuery(db, query), TicketActions, TicketTarget, query, now, initial.ExpiresAt, token);
        var current = await transport.ReadSessionAuditAccessAsync(access, token);
        if (current.ExpiresAt.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException();
        }
        return current.ExpiresAt < page.ExpiresAt ? page with
        {
            ExpiresAt = current.ExpiresAt
        } : page;
    }

    /// <summary>Exclude even authenticated subject and source-session bindings from the database projection.</summary>
    private static IQueryable<Row<BrowserMutation>> TransitionsQuery(AdminSessionDbContext db, AuditQuery query)
    {
        var rows = db.Set<BrowserSessionAudit>().AsNoTracking();
        if (query.Action is { } action)
        {
            var operation = BrowserActions.Single(pair => pair.Value == action).Key;
            rows = rows.Where(row => row.Operation == operation);
        }
        return rows.Select(row => new Row<BrowserMutation>
        {
            Id = row.Id,
            OccurredAt = row.OccurredAt,
            Operation = row.Operation,
            Correlation = row.CorrelationId,
            Related = row.RelatedCorrelationId
        });
    }

    /// <summary>Only committed ticket operations have a public interpretation. Never join to a ticket or select a digest.</summary>
    private static IQueryable<Row<SessionMutation>> MutationsQuery(AdminSessionDbContext db, AuditQuery query)
    {
        var rows = db.Set<AdminSessionAudit>().AsNoTracking().Where(row => row.Outcome == SessionMutationOutcome.Committed);
        if (query.Action is { } action)
        {
            var operation = TicketActions.Single(pair => pair.Value == action).Key;
            rows = rows.Where(row => row.Operation == operation);
        }
        return rows.Select(row => new Row<SessionMutation>
        {
            Id = row.Id,
            OccurredAt = row.OccurredAt,
            Operation = row.Operation,
            Correlation = row.CorrelationId
        });
    }

    /// <summary>Seek and sort on the same provider before deriving public references. Preserve full UTC tick precision.</summary>
    private static async Task<AuditPage> PageAsync<T>(IQueryable<Row<T>> source, Dictionary<T, string> actions, string target,
        AuditQuery query, DateTimeOffset now, DateTimeOffset expiry, CancellationToken token) where T : notnull
    {
        var until = query.Until ?? checked(now.ToUnixTimeSeconds() + 1);
        var from = query.From ?? Math.Max(0, until - (long)TimeSpan.FromDays(AuditQuery.DefaultDays).TotalSeconds);
        var start = query.Boundary(from);
        var end = query.Boundary(until);
        source = source.Where(row => row.OccurredAt >= start && row.OccurredAt < end);
        if (query.Last is { } boundary)
        {
            source = source.Where(row => row.OccurredAt < boundary || row.OccurredAt == boundary && row.Id.CompareTo(query.Id) < 0);
        }
        var rows = await source.OrderByDescending(row => row.OccurredAt).ThenByDescending(row => row.Id).Take(query.Size + 1).ToListAsync(token);
        var items = rows.Take(query.Size).Select(row => new AuditEntry(new(row.OccurredAt, TimeSpan.Zero),
            actions[row.Operation], Committed, Actor, null, target, null, AuditRules.Correlation(row.Correlation),
            row.Related is { } related ? AuditRules.Correlation(related) : null)).ToArray();
        var next = rows.Count > query.Size ? query.Position(from, until, rows[query.Size - 1].OccurredAt, rows[query.Size - 1].Id) : null;
        return new(items, DateTimeOffset.FromUnixTimeSeconds(from), DateTimeOffset.FromUnixTimeSeconds(until), query.Size, next, expiry);
    }
}
