using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

/// <summary>Only these code-owned names may be used as queue labels.</summary>
internal enum WorkQueue
{
    ApplicationGrants, SubjectGrants, CatalogueDeletion, AccountDeletion, Platform, Browser, Ticket
}

/// <summary>Oldest observation for runnable jobs or earliest due time for outstanding audit leases and retries.</summary>
internal sealed record QueueSample(int Pending, bool Capped, long Delay, long Observed)
{
    private const int Limit = 64;

    /// <summary>Seek one extra timestamp per indexed state. Merge the two grant states only after bounding each result.</summary>
    internal static async Task<QueueSample> ReadAsync(DbContext db, WorkQueue queue, long now, CancellationToken token)
    {
        var times = await PageAsync(db, queue, GrantJobState.Queued, token);
        if (queue is WorkQueue.ApplicationGrants or WorkQueue.SubjectGrants)
        {
            times = [.. times, .. await PageAsync(db, queue, GrantJobState.Processing, token)];
        }
        var oldest = times.Length == 0 ? now : times.Min();
        return new(Math.Min(times.Length, Limit), times.Length > Limit, Math.Max(0, now - oldest), now);
    }

    /// <summary>Project timestamps only. Reading through the account processor would also prune receipts.</summary>
    private static Task<long[]> PageAsync(DbContext db, WorkQueue queue, GrantJobState state, CancellationToken token)
    {
        IQueryable<long> times = queue switch
        {
            WorkQueue.ApplicationGrants => db.Set<ApplicationGrantJob>().Where(row => row.State == state).Select(row => row.ObservedAt),
            WorkQueue.SubjectGrants => db.Set<SubjectGrantJob>().Where(row => row.State == state).Select(row => row.ObservedAt),
            WorkQueue.CatalogueDeletion => db.Set<CatalogueDeletion>().Where(row => row.State == CatalogueDeletionState.Queued)
                .Select(row => row.ObservedAt),
            WorkQueue.AccountDeletion => db.Set<AccountDeletionJob>().Where(row => row.State == AccountDeletionState.Pending)
                .Select(row => row.UpdatedAt),
            _ => db.Set<AuditDispatch>().Where(row => row.Journal == Journal(queue) && row.DueAt != null).Select(row => row.DueAt!.Value)
        };
        return times.OrderBy(time => time).Take(Limit + 1).ToArrayAsync(token);
    }

    /// <summary>Restrict delivery probes to named ledger partitions.</summary>
    private static AuditJournal Journal(WorkQueue queue) => queue switch
    {
        WorkQueue.Platform => AuditJournal.Platform,
        WorkQueue.Browser => AuditJournal.Browser,
        WorkQueue.Ticket => AuditJournal.Ticket,
        _ => throw new InvalidOperationException()
    };
}
