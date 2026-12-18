using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Fence each claim, including the initial insert, independently of external I/O.</summary>
internal static class AuditLeases
{
    internal const int LeaseSeconds = 60, Batch = 16, SlowRetry = 6;
    private const int FirstDelay = 5, SlowDelay = 3600;

    /// <summary>Keep recovery and discovery independent so a steady stream in either cannot starve the other.</summary>
    internal static Task<AuditDispatch[]> DueAsync(DbContext db, AuditJournal journal, long now, CancellationToken token)
    {
        return db.Set<AuditDispatch>().AsNoTracking().Where(row => row.Journal == journal && row.DueAt <= now)
            .OrderBy(row => row.DueAt).ThenBy(row => row.EventId).Take(Batch).ToArrayAsync(token);
    }

    /// <summary>Only one owner may advance the observed revision. A lost insert race requires a real competing receipt.</summary>
    internal static async Task<AuditDispatch?> ClaimAsync(DbContext db, AuditDispatch candidate, long now, CancellationToken token)
    {
        var claim = new AuditDispatch
        {
            Journal = candidate.Journal,
            EventId = candidate.EventId,
            Revision = Guid.NewGuid(),
            Attempts = Math.Min(candidate.Attempts + 1, SlowRetry),
            DueAt = now + LeaseSeconds
        };
        if (candidate.Attempts > 0)
        {
            var changed = await Current(db, candidate).Where(row => row.DueAt <= now).ExecuteUpdateAsync(update => update
                .SetProperty(row => row.Revision, claim.Revision)
                .SetProperty(row => row.Attempts, claim.Attempts)
                .SetProperty(row => row.DueAt, claim.DueAt), token);
            return changed == 1 ? claim : null;
        }
        db.Add(claim);
        try
        {
            await db.SaveChangesAsync(token);
            return claim;
        }
        catch (DbUpdateException)
        {
            if (!await db.Set<AuditDispatch>().AnyAsync(row => row.Journal == claim.Journal && row.EventId == claim.EventId, token))
            {
                throw;
            }
            return null;
        }
        finally
        {
            db.Entry(claim).State = EntityState.Detached;
        }
    }

    /// <summary>Limit poison probes to once an hour without silently discarding a failed delivery.</summary>
    internal static async Task<bool> FinishAsync(DbContext db, AuditDispatch claim, long now, bool delivered, CancellationToken token)
    {
        var delay = claim.Attempts >= SlowRetry ? SlowDelay : FirstDelay << (claim.Attempts - 1);
        long? retry = delivered ? null : now + delay;
        long? completed = delivered ? now : null;
        var revision = Guid.NewGuid();
        return await Current(db, claim).Where(row => row.DueAt > now).ExecuteUpdateAsync(update => update
            .SetProperty(row => row.Revision, revision)
            .SetProperty(row => row.DueAt, retry)
            .SetProperty(row => row.DeliveredAt, completed), token) == 1;
    }

    /// <summary>Never accept a stale, already acknowledged or rescheduled attempt.</summary>
    private static IQueryable<AuditDispatch> Current(DbContext db, AuditDispatch observed) =>
        db.Set<AuditDispatch>().Where(row => row.Journal == observed.Journal && row.EventId == observed.EventId &&
            row.Revision == observed.Revision && row.DeliveredAt == null);
}
