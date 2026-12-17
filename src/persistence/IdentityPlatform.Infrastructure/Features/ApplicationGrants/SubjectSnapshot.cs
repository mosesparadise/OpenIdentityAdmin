using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Infrastructure.Features.ApplicationGrants;

/// <summary>Freezes exact native grant identities under governance. No timestamp cutoff or later rescan can expand this set.</summary>
internal sealed record SubjectSnapshot(string Subject, string Version, SubjectSnapshot.Entry[] Entries)
{
    /// <summary>Retain only the managed authorization and its owning registration.</summary>
    internal sealed record Entry(string Id, string ApplicationId);

    /// <summary>Reads a single requested job or the most recent decision for a subject and a fresh review of live grants.</summary>
    internal static async Task<SubjectReview> ReviewAsync(PlatformDbContext db, string? subject, Guid? id,
        DateTimeOffset expiry, CancellationToken token)
    {
        var jobs = db.Set<SubjectGrantJob>().AsNoTracking();
        var job = id.HasValue ? await jobs.SingleOrDefaultAsync(row => row.Id == id, token) :
            await jobs.Where(row => row.Subject == subject).OrderByDescending(row => row.Sequence).FirstOrDefaultAsync(token);
        if (id.HasValue && job is null || subject is not null && job is not null && job.Subject != subject)
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Missing);
        }
        var snapshot = await CaptureAsync(db, subject ?? job!.Subject, token);
        return snapshot.View(job, expiry);
    }

    /// <summary>Returns bounded public counters without disclosing the approver, key, membership, or stored token data.</summary>
    internal SubjectReview View(SubjectGrantJob? job, DateTimeOffset expiry) => new(Subject, Version, Entries.Length,
        job is null ? null : new SubjectProgress(job.Id, GrantProjection.State(job.State), GrantProjection.Failure(job.Failure),
            job.Processed, job.Total, ApplicationVersion.Create(job.Id.ToString(), job.Revision), SubjectProgress.Link(job.Id, false)), expiry);

    /// <summary>Require the exact human identity and registration profile even on providers with padded comparisons.</summary>
    internal static async Task<SubjectSnapshot> CaptureAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var account = await db.Users.AsNoTracking().Where(row => row.Id == subject)
            .Select(row => new { row.Id, row.SecurityStamp }).SingleOrDefaultAsync(token);
        if (account?.Id != subject || MachineClientRules.IsMachineSubject(subject))
        {
            throw new ApplicationMutationRejected(ApplicationMutationFailure.Missing);
        }
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        var decisions = await ManagedWithdrawal.Grants(db).Where(row =>
            (collation == null ? row.Subject : EF.Functions.Collate(row.Subject!, collation)) == subject &&
            (row.Status == Statuses.Valid || row.Tokens.Any(value => value.Status == Statuses.Valid)) &&
            db.Set<ApplicationPolicy>().Any(policy => policy.Profile != MachineClientRules.Profile && policy.Profile != MachineClientRules.KeyProfile &&
                policy.ApplicationId == (collation == null ? row.Application!.Id : EF.Functions.Collate(row.Application!.Id!, collation))))
            .Select(row => new { row.Id, row.Subject, row.Type, App = row.Application!.Id })
            .Take(ManagedLoginRules.AuthorizationLimit + 1).ToArrayAsync(token);
        if (decisions.Length > ManagedLoginRules.AuthorizationLimit || decisions.Any(row => row.Subject != subject ||
            row.Type is not (AuthorizationTypes.Permanent or AuthorizationTypes.AdHoc) ||
            !ApplicationEditorRules.IsText(row.Id, ApplicationProjection.IdentifierLength) ||
            !ApplicationEditorRules.IsText(row.App, ApplicationProjection.IdentifierLength)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var entries = decisions.Select(row => new Entry(row.Id!, row.App!)).OrderBy(row => row.Id, StringComparer.Ordinal).ToArray();
        // Every privileged decision appends one immutable audit under governance, including replacement or withdrawal.
        var decisionsRecorded = await db.Set<ApplicationConsentAudit>().LongCountAsync(token);
        var key = FactorBinding.Digest(subject);
        var through = await db.Set<ConsentSuspension>().AsNoTracking().Where(row => row.Subject == key).Select(row => row.Through).SingleOrDefaultAsync(token);
        var fingerprint = FactorBinding.Digest(new
        {
            account,
            entries,
            decisionsRecorded,
            through
        });
        return new(subject, ApplicationVersion.Create(fingerprint, 1), entries);
    }

    /// <summary>Reconstructs the admission digest without mutable progress or provider-specific ordering.</summary>
    internal static string Digest(string subject, Entry[] entries) => FactorBinding.Digest(new { subject, entries });
}
