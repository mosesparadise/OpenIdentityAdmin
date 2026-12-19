using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Database;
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
    internal static Task<HandoffReport> CheckAsync(DbContext db, AuditJournal journal, string directory, int page,
        CancellationToken token)
        => InspectPageAsync(db, journal, directory, page, null, token);

    /// <summary>Collect verified canonical bytes during the same private-file comparison. Callers must check the entire report before use.</summary>
    internal static async Task<HandoffReport> InspectPageAsync(DbContext db, AuditJournal journal, string directory, int page,
        Action<AuditDispatch, byte[]>? verified, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, MaximumPage);
        using var files = new PrivateHandoff(directory);
        var batch = await BatchAsync(db, journal, files, page, null, verified, token);
        return batch.Report;
    }

    /// <summary>Start at the first acknowledgement, carry the lookahead forward and never issue partial evidence.</summary>
    internal static async Task<(HandoffReport Report, string? Record)> CaptureAsync(DbContext db, AuditJournal journal,
        string directory, Guid snapshot, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var files = new PrivateHandoff(directory);
        using var digest = new EvidenceDigest();
        Guid? next = null;
        for (var page = 0; ; page++)
        {
            var batch = await BatchAsync(db, journal, files, page, next, digest.Append, token);
            var report = batch.Report;
            if (report.Examined == 0 || report.Examined != report.Verified || (report.HasMore && page == MaximumPage))
            {
                return (report, null);
            }
            if (!report.HasMore)
            {
                return (report, digest.Finish(snapshot, db.GetDatabaseProvider().Id, journal));
            }
            next = batch.Next;
        }
    }

    /// <summary>Use the receipt index for continuation. A missing lookahead invalidates the entire sweep.</summary>
    private static async Task<(HandoffReport Report, Guid? Next)> BatchAsync(DbContext db, AuditJournal journal,
        PrivateHandoff files, int page, Guid? next, Action<AuditDispatch, byte[]>? accept, CancellationToken token)
    {
        var query = db.Set<AuditDispatch>().AsNoTracking()
            .Where(row => row.Journal == journal && row.DueAt == null && row.DeliveredAt != null);
        var ordered = query.OrderBy(row => row.EventId);
        var window = await (next is Guid first
            ? query.Where(row => row.EventId.CompareTo(first) >= 0).OrderBy(row => row.EventId)
            : ordered.Skip(checked(page * PageSize))).Take(PageSize + 1).ToArrayAsync(token);
        if (next.HasValue && window.FirstOrDefault()?.EventId != next)
        {
            throw new InvalidDataException();
        }
        var receipts = window.Take(PageSize).ToArray();
        var entries = await ReadAsync(db, journal, receipts.Select(row => row.EventId).ToArray(), token);
        var more = window.Length > receipts.Length;
        var report = Compare(journal, page, more, receipts, entries, files, accept, token);
        token.ThrowIfCancellationRequested();
        return (report, more ? window[^1].EventId : null);
    }

    /// <summary>Feed the digest only with bytes that matched the pinned file and current journal projection.</summary>
    private static HandoffReport Compare(AuditJournal journal, int page, bool more, AuditDispatch[] receipts,
        Dictionary<Guid, AuditEntry> entries, PrivateHandoff files, Action<AuditDispatch, byte[]>? accept, CancellationToken token)
    {
        int verified = 0, missing = 0, changed = 0, unsafeFile = 0, absent = 0;
        foreach (var dispatch in receipts)
        {
            token.ThrowIfCancellationRequested();
            if (!entries.TryGetValue(dispatch.EventId, out var entry))
            {
                absent++;
                continue;
            }
            var document = AuditSpool.Encode(dispatch, entry);
            switch (files.Compare(dispatch, document))
            {
                case FileFinding.Verified:
                    accept?.Invoke(dispatch, document);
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
        return new(journal.ToString(), page, more, receipts.Length, verified, missing, changed, unsafeFile, absent);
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
