using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Committed journal rows are the outbox. Never advance a timestamp watermark past late commits.</summary>
internal static class AuditSource
{
    internal const int ScanSize = 2048;

    /// <summary>Project only keys for discovery and keep the anti-join inside the current database.</summary>
    internal static async Task<(AuditDispatch[] Rows, Guid? Next)> DiscoverAsync(DbContext db, AuditJournal journal,
        Guid? after, CancellationToken token)
    {
        IQueryable<Guid> keys = journal switch
        {
            AuditJournal.Platform => db.Set<SecurityAuditIntent>().Select(row => row.Id),
            AuditJournal.Browser => db.Set<BrowserSessionAudit>().Select(row => row.Id),
            AuditJournal.Ticket => db.Set<AdminSessionAudit>().Select(row => row.Id),
            _ => throw new InvalidOperationException()
        };
        if (after is { } boundary)
        {
            keys = keys.Where(id => id.CompareTo(boundary) > 0);
        }
        var ledger = db.Set<AuditDispatch>().Where(row => row.Journal == journal);
        var window = await keys.OrderBy(id => id).Take(ScanSize)
            .Select(id => new { Id = id, Known = ledger.Any(row => row.EventId == id) }).ToArrayAsync(token);
        var rows = window.Where(item => !item.Known).Take(AuditLeases.Batch)
            .Select(item => new AuditDispatch { Journal = journal, EventId = item.Id }).ToArray();
        // Wrap around after a sweep so an earlier ID that commits later is never permanently skipped.
        Guid? next = rows.Length == AuditLeases.Batch ? rows[^1].EventId : window.Length == ScanSize ? window[^1].Id : null;
        return (rows, next);
    }

    /// <summary>Read from the owning store after the lease commits. Never load ticket digests or session bindings.</summary>
    internal static async Task<AuditEntry> ReadAsync(DbContext db, AuditDispatch dispatch, CancellationToken token)
    {
        var id = dispatch.EventId;
        switch (dispatch.Journal)
        {
            case AuditJournal.Platform:
                var intent = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == id, token);
                return AuditProjection.Platform(intent);
            case AuditJournal.Browser:
                var browser = await db.Set<BrowserSessionAudit>().Where(row => row.Id == id)
                    .Select(row => new { row.OccurredAt, row.Operation, row.CorrelationId, row.RelatedCorrelationId }).SingleAsync(token);
                return AuditProjection.Session(browser.OccurredAt, AuditProjection.BrowserActions[browser.Operation],
                    AuditProjection.BrowserTarget, browser.CorrelationId, browser.RelatedCorrelationId);
            case AuditJournal.Ticket:
                var ticket = await db.Set<AdminSessionAudit>().Where(row => row.Id == id && row.Outcome == SessionMutationOutcome.Committed)
                    .Select(row => new { row.OccurredAt, row.Operation, row.CorrelationId }).SingleAsync(token);
                return AuditProjection.Session(ticket.OccurredAt, AuditProjection.TicketActions[ticket.Operation],
                    AuditProjection.TicketTarget, ticket.CorrelationId, null);
            default:
                throw new InvalidOperationException();
        }
    }
}
