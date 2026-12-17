using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ApplicationGrants;

/// <summary>Commits durable progress and its finite audit evidence together. The owning transaction performs the final commit.</summary>
internal static class SubjectJournal
{
    private const string Actor = "User", Target = "SubjectGrantJob", Accepted = "Accepted";
    private const string Request = "account-request", Security = "security-review";
    private const string Submit = "subject-revoke-", Resume = "subject-resume-";
    private const string Advanced = "subject-grants-advanced", Finished = "subject-grants-revoked", Stopped = "subject-grants-stopped";

    /// <summary>Reads only the reviewed set and verifies its subject, order, cardinality and processed prefix.</summary>
    internal static async Task<SubjectGrantTarget[]> TargetsAsync(PlatformDbContext db, SubjectGrantJob job, CancellationToken token)
    {
        var approval = await db.Set<SubjectGrantApproval>().AsNoTracking().SingleAsync(row => row.RequestKey == job.Approval, token);
        var audit = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == approval.AuditId, token);
        if (approval.JobId != job.Id || audit.ActorType != Actor || audit.ActorId != job.Actor ||
            audit.TargetType != Target || audit.TargetId != job.Id.ToString() || audit.Outcome != Accepted ||
            audit.Event is not (Submit + Request or Submit + Security or Resume + Request or Resume + Security))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var rows = await db.Set<SubjectGrantTarget>().AsNoTracking().Where(row => row.JobId == job.Id)
            .Take(ManagedLoginRules.AuthorizationLimit + 1).ToArrayAsync(token);
        var ordered = rows.OrderBy(row => row.AuthorizationId, StringComparer.Ordinal).ToArray();
        var entries = ordered.Select(row => new SubjectSnapshot.Entry(row.AuthorizationId, row.ApplicationId)).ToArray();
        if (rows.Length != job.Total || rows.Length > ManagedLoginRules.AuthorizationLimit ||
            SubjectSnapshot.Digest(job.Subject, entries) != job.Snapshot ||
            ordered.Where((row, index) => row.Processed != (index < job.Processed)).Any())
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return ordered;
    }

    /// <summary>Binds each new approval and progress transition to a specific audit, using only finite reason codes.</summary>
    internal static async ValueTask SaveAsync(PlatformDbContext db, SubjectGrantJob job, CancellationToken token,
        string? reason = null, string? hash = null)
    {
        var audit = new SecurityAuditIntent
        {
            Event = reason is null ? Transition(job.State) : (job.Revision == 1 ? Submit : Resume) + reason,
            ActorType = Actor,
            ActorId = job.Actor,
            TargetType = Target,
            TargetId = job.Id.ToString(),
            OccurredAt = job.ObservedAt,
            Outcome = job.State == GrantJobState.Stopped ? GrantProjection.Failure(job.Failure) : Accepted
        };
        db.Add(audit);
        if (hash is not null)
        {
            db.Add(new SubjectGrantApproval { JobId = job.Id, AuditId = audit.Id, RequestKey = job.Approval, RequestHash = hash });
        }
        var witness = FactorBinding.Digest(audit);
        var expected = FactorBinding.Digest(job);
        await db.SaveChangesAsync(token);
        var actual = await db.Set<SubjectGrantJob>().AsNoTracking().SingleAsync(row => row.Id == job.Id, token);
        var evidence = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, token);
        var approval = await db.Set<SubjectGrantApproval>().AsNoTracking().SingleAsync(row => row.RequestKey == job.Approval, token);
        if (FactorBinding.Digest(actual) != expected || FactorBinding.Digest(evidence) != witness || approval.JobId != actual.Id ||
            hash is not null && (approval.AuditId != evidence.Id || approval.RequestHash != hash))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await TargetsAsync(db, actual, token);
    }

    /// <summary>Expose no raw worker error or account material.</summary>
    private static string Transition(GrantJobState state) => state switch
    {
        GrantJobState.Processing => Advanced,
        GrantJobState.Succeeded => Finished,
        GrantJobState.Stopped => Stopped,
        _ => throw ProtocolStorageOwner.Unavailable()
    };
}
