using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditIntegrity;

/// <summary>One bounded page of acknowledged receipts. No key or file information crosses the operator boundary.</summary>
internal sealed record HandoffReport(string Journal, int Page, bool HasMore, int Examined, int Verified,
    int Missing, int Changed, int Unsafe, int MissingSource);

/// <summary>Read from the ledger first so a missing source never disappears through an inner join.</summary>
internal static class HandoffVerification
{
    internal const int PageSize = 128;
    // Cover the million-record reference dataset while bounding the largest requested index offset.
    private const int MaximumReceipts = 1_048_576;
    internal const int MaximumPage = MaximumReceipts / PageSize - 1;

    /// <summary>Read at most one extra key. Close both database reads before touching the first handoff file.</summary>
    internal static async Task<HandoffReport> CheckAsync(DbContext db, AuditJournal journal, string directory, int page,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, MaximumPage);
        using var files = new PrivateHandoff(directory);
        var window = await db.Set<AuditDispatch>()
            .Where(row => row.Journal == journal && row.DueAt == null && row.DeliveredAt != null)
            .OrderBy(row => row.EventId).Skip(checked(page * PageSize)).Take(PageSize + 1)
            .Select(row => row.EventId).ToArrayAsync(token);
        var ids = window.Take(PageSize).ToArray();
        var entries = await ReadAsync(db, journal, ids, token);
        int verified = 0, missing = 0, changed = 0, unsafeFile = 0, absent = 0;
        foreach (var id in ids)
        {
            token.ThrowIfCancellationRequested();
            if (!entries.TryGetValue(id, out var entry))
            {
                absent++;
                continue;
            }
            var dispatch = new AuditDispatch { Journal = journal, EventId = id };
            switch (files.Compare(dispatch, AuditSpool.Encode(dispatch, entry)))
            {
                case FileFinding.Verified:
                    verified++;
                    break;
                case FileFinding.Missing:
                    missing++;
                    break;
                case FileFinding.Changed:
                    changed++;
                    break;
                case FileFinding.Unsafe:
                    unsafeFile++;
                    break;
                default:
                    throw new InvalidOperationException();
            }
        }
        token.ThrowIfCancellationRequested();
        return new(journal.ToString(), page, window.Length > ids.Length, ids.Length, verified, missing, changed, unsafeFile, absent);
    }

    /// <summary>Reuse the delivery projection for one bounded set. Keep ticket digests, session bindings and payloads in storage.</summary>
    private static Task<Dictionary<Guid, AuditEntry>> ReadAsync(DbContext db, AuditJournal journal, Guid[] ids, CancellationToken token) =>
        journal switch
        {
            AuditJournal.Platform => db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => ids.Contains(row.Id))
                .ToDictionaryAsync(row => row.Id, AuditProjection.Platform, token),
            AuditJournal.Browser => db.Set<BrowserSessionAudit>().Where(row => ids.Contains(row.Id))
                .Select(row => new { row.Id, row.OccurredAt, row.Operation, row.CorrelationId, row.RelatedCorrelationId })
                .ToDictionaryAsync(row => row.Id, row => AuditProjection.Session(row.OccurredAt, AuditProjection.BrowserActions[row.Operation],
                    AuditProjection.BrowserTarget, row.CorrelationId, row.RelatedCorrelationId), token),
            AuditJournal.Ticket => db.Set<AdminSessionAudit>().Where(row => ids.Contains(row.Id) && row.Outcome == SessionMutationOutcome.Committed)
                .Select(row => new { row.Id, row.OccurredAt, row.Operation, row.CorrelationId })
                .ToDictionaryAsync(row => row.Id, row => AuditProjection.Session(row.OccurredAt, AuditProjection.TicketActions[row.Operation],
                    AuditProjection.TicketTarget, row.CorrelationId, null), token),
            _ => throw new InvalidOperationException()
        };
}
