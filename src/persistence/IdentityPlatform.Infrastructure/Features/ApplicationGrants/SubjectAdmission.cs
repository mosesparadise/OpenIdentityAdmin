using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ApplicationGrants;

/// <summary>Admits one exact review or version-bound recovery after fresh operator checks under governance ownership.</summary>
internal static class SubjectAdmission
{
    /// <summary>Replay compares all submitted fields and never recomputes membership for an existing job.</summary>
    internal static ValueTask<SubjectReview> StageAsync(ProtocolStorageScope scope, string actor, Guid key,
        SubjectRevocation input, DateTimeOffset deadline, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var hash = FactorBinding.Digest(new
        {
            actor,
            key,
            input
        });
        var receipt = await db.Set<SubjectGrantApproval>().AsNoTracking().SingleOrDefaultAsync(row => row.RequestKey == key, current);
        if (receipt is not null)
        {
            if (receipt.RequestHash != hash)
            {
                throw new ApplicationMutationRejected(ApplicationMutationFailure.Duplicate);
            }
            return await SubjectSnapshot.ReviewAsync(db, null, receipt.JobId, deadline, current);
        }
        var snapshot = await SubjectSnapshot.CaptureAsync(db, input.Subject, current);
        if (actor != input.Subject && snapshot.Entries.Length != 0)
        {
            await new CeremonyLocks(db).AcquireAsync(new(false, false, [], [input.Subject]), current);
        }
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        var job = input.ResumeJobId is { } id ? await ContinueAsync(db, input, actor, key, id, now, current) :
            await StartAsync(db, input, actor, key, snapshot, now, current);
        await SubjectJournal.SaveAsync(db, job, current, input.Reason, hash);
        if (input.ResumeJobId is null)
        {
            await ConsentSuspension.RequireCurrentAsync(db, input.Subject, current);
        }
        return await SubjectSnapshot.ReviewAsync(db, null, job.Id, deadline, current);
    }, token, write: true);

    /// <summary>Rejects concurrent or stale submissions before invalidating existing preapproval and fencing native IDs.</summary>
    private static async Task<SubjectGrantJob> StartAsync(PlatformDbContext db, SubjectRevocation input, string actor, Guid key,
        SubjectSnapshot snapshot, long now, CancellationToken token)
    {
        if (await db.Set<SubjectGrantJob>().AnyAsync(row => row.Subject == input.Subject && row.State != GrantJobState.Succeeded, token))
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Duplicate);
        }
        if (input.Version != snapshot.Version)
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Stale);
        }
        await ConsentSuspension.RevokeAsync(db, input.Subject, token);
        var job = new SubjectGrantJob
        {
            Actor = actor,
            Approval = key,
            Subject = input.Subject,
            ObservedAt = now,
            Sequence = await ConsentSuspension.SequenceAsync(db, token),
            Total = snapshot.Entries.Length,
            State = snapshot.Entries.Length == 0 ? GrantJobState.Succeeded : GrantJobState.Queued,
            Snapshot = SubjectSnapshot.Digest(input.Subject, snapshot.Entries)
        };
        db.Add(job);
        db.AddRange(snapshot.Entries.Select(entry => new SubjectGrantTarget
        {
            JobId = job.Id,
            AuthorizationId = entry.Id,
            ApplicationId = entry.ApplicationId
        }));
        return job;
    }

    /// <summary>Accepts a new operator for only the reviewed stopped revision, without suspending new approvals.</summary>
    private static async Task<SubjectGrantJob> ContinueAsync(PlatformDbContext db, SubjectRevocation input,
        string actor, Guid key, Guid id, long now, CancellationToken token)
    {
        var job = await db.Set<SubjectGrantJob>().SingleOrDefaultAsync(row => row.Id == id, token);
        if (job?.Subject != input.Subject)
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Missing);
        }
        if (!ApplicationVersion.Matches(input.Version, id.ToString(), job.Revision))
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Stale);
        }
        if (job.State != GrantJobState.Stopped || now < job.ObservedAt)
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.SameState);
        }
        job.Actor = actor;
        job.Approval = key;
        job.Revision = checked(job.Revision + 1);
        job.ObservedAt = now;
        job.State = GrantJobState.Queued;
        job.Failure = GrantJobFailure.None;
        return job;
    }
}
