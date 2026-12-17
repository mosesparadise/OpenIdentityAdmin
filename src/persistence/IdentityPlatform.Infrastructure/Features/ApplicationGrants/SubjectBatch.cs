using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Infrastructure.Features.ApplicationGrants;

/// <summary>Drains a bounded slice in fresh ownership. A failed or stale approval cannot remove admission protection.</summary>
internal static class SubjectBatch
{
    internal const int BatchSize = 8;

    /// <summary>On an ambiguous result, stop only the original still-runnable revision in a separate transaction.</summary>
    internal static async Task<bool> ExecuteAsync(IServiceScopeFactory factory, Guid jobId, TimeProvider clock, CancellationToken token)
    {
        var attempt = new Attempt(jobId);
        try
        {
            return await RunAsync(factory, clock, attempt, false, token);
        }
        catch when (!token.IsCancellationRequested && attempt.Revision > 0)
        {
            return await RunAsync(factory, clock, attempt, true, token);
        }
    }

    /// <summary>Complete actual disposal before any failure observation can begin.</summary>
    private static async Task<bool> RunAsync(IServiceScopeFactory factory, TimeProvider clock, Attempt attempt, bool stop, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => OwnedAsync(scope, attempt, stop, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Reloads after serialization and rechecks current actor authority on both sides of the native changes.</summary>
    private static async ValueTask<bool> OwnedAsync(ProtocolStorageScope scope, Attempt attempt, bool stop, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var db = (PlatformDbContext)scope.Owner.Database;
        var candidate = await scope.Owner.RunAsync(async ct => await db.Set<SubjectGrantJob>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == attempt.Id, ct), token);
        if (candidate is null || candidate.State is not (GrantJobState.Queued or GrantJobState.Processing) ||
            stop && candidate.Revision != attempt.Revision)
        {
            return false;
        }
        attempt.Revision = candidate.Revision;
        ProtocolAdmissionOwnership? ownership = null;
        if (stop)
        {
            await scope.Owner.RunAsync(async ct => await new CeremonyLocks(db).AcquireAsync(new(true, false, [], []), ct), token, write: true);
        }
        else
        {
            ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, candidate.Actor, token);
        }
        var job = await scope.Owner.RunAsync(async ct => await db.Set<SubjectGrantJob>().SingleAsync(row => row.Id == attempt.Id, ct), token);
        if (job.Revision != candidate.Revision || candidate.Actor != job.Actor || candidate.Approval != job.Approval)
        {
            return false;
        }
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        if (ownership is null || now < job.ObservedAt || !await GrantActor.AllowsAsync(scope, ownership, token))
        {
            job.Failure = stop ? attempt.Failure : now < job.ObservedAt ? GrantJobFailure.Clock : GrantJobFailure.Authority;
            job.State = GrantJobState.Stopped;
            await SaveAsync(scope, db, job, token);
        }
        else
        {
            await AdvanceAsync(scope, db, job, token);
            if (!await GrantActor.AllowsAsync(scope, ownership, token))
            {
                attempt.Failure = GrantJobFailure.Authority;
                throw ProtocolStorageOwner.Unavailable();
            }
        }
        await transaction.CommitAsync(token);
        return true;
    }

    /// <summary>Only immutable membership can be processed. Mark a row complete after manager revocation of its family.</summary>
    private static async ValueTask AdvanceAsync(ProtocolStorageScope scope, PlatformDbContext db, SubjectGrantJob job, CancellationToken token)
    {
        if (job.Actor != job.Subject)
        {
            await scope.Owner.RunAsync(async ct => await new CeremonyLocks(db).AcquireAsync(new(false, false, [], [job.Subject]), ct), token, write: true);
        }
        var rows = await scope.Owner.RunAsync(async ct => await SubjectJournal.TargetsAsync(db, job, ct), token);
        var batch = rows.Skip(job.Processed).Take(BatchSize).ToArray();
        if (batch.Length == 0)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        foreach (var row in batch)
        {
            await ManagedWithdrawal.EndTargetAsync(scope, job.Subject, job.Actor, row.AuthorizationId, row.ApplicationId, token);
        }
        foreach (var row in batch)
        {
            db.Attach(row);
            row.Processed = true;
        }
        job.Processed += batch.Length;
        job.State = job.Processed == job.Total ? GrantJobState.Succeeded : GrantJobState.Processing;
        await SaveAsync(scope, db, job, token);
        await scope.Owner.RunAsync(ct => VerifyAsync(db, job, batch, ct), token);
    }

    /// <summary>Reconcile the exact owner and native revocation state after the final save callbacks.</summary>
    private static async ValueTask VerifyAsync(PlatformDbContext db, SubjectGrantJob job, SubjectGrantTarget[] batch, CancellationToken token)
    {
        var ids = batch.Select(row => row.AuthorizationId).ToArray();
        var stored = await ManagedWithdrawal.Grants(db).Where(row => ids.Contains(row.Id!) && row.Status == Statuses.Revoked)
            .Select(row => new { row.Subject, row.Id, App = row.Application!.Id }).ToArrayAsync(token);
        if (stored.Length != ids.Length || batch.Any(target => !stored.Any(row => row.Subject == job.Subject &&
                row.Id == target.AuthorizationId && row.App == target.ApplicationId)) ||
            await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Authorization != null &&
                ids.Contains(row.Authorization.Id!) && row.Status != Statuses.Revoked, token) ||
            await db.Set<OfflineSession>().AnyAsync(row => ids.Contains(row.AuthorizationId!) && !row.Blocked, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Persist only monotonic progress and a matching journal entry.</summary>
    private static ValueTask SaveAsync(ProtocolStorageScope scope, PlatformDbContext db, SubjectGrantJob job, CancellationToken token)
    {
        job.ObservedAt = Math.Max(job.ObservedAt, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds());
        job.Revision = checked(job.Revision + 1);
        return scope.Owner.RunAsync(ct => SubjectJournal.SaveAsync(db, job, ct), token, write: true);
    }

    /// <summary>Binds failure observation to the selected revision so a competing commit always wins.</summary>
    private sealed class Attempt(Guid id)
    {
        internal Guid Id => id;
        internal long Revision
        {
            get; set;
        }
        internal GrantJobFailure Failure { get; set; } = GrantJobFailure.Storage;
    }
}
