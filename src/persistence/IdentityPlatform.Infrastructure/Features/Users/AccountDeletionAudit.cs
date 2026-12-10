using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Requires the durable original acceptance before any worker can turn a queued row into destructive authority.</summary>
internal static class AccountDeletionAudit
{
    private const int DuplicateLimit = 2;
    private const string User = "User", Accepted = "Accepted";

    /// <summary>Rejects missing, duplicate or changed acceptance evidence both before work and after the batch's last save.</summary>
    internal static async Task RequireAdmissionAsync(PlatformDbContext db, AccountDeletionJob job, CancellationToken token)
    {
        var rows = await db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.CorrelationId == job.Id && row.Event == AccountDeletionJob.Accepted)
            .Take(DuplicateLimit).ToArrayAsync(token);
        if (rows.Length != 1 || !UserProfileVersion.IsCanonical(job.AcceptedVersion))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var row = rows[0];
        if (row.Event != AccountDeletionJob.Accepted || row.ActorType != User || row.ActorId != job.OriginalActorId ||
            row.TargetType != AccountDeletionJob.TargetType || row.TargetId != job.SubjectId || row.Outcome != Accepted ||
            row.OccurredAt != job.AcceptedAt || row.RelatedCorrelationId is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
