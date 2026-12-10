using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Separates an ordinary account's destructive review from the retained job status after admission.</summary>
internal static class DeletionTarget
{
    private const string ReviewDomain = "user-delete-v1", JobDomain = "user-deletion-job-v1", IdFormat = "N";

    /// <summary>Binds the displayed native identity, status and concurrency stamp to the deletion-specific action.</summary>
    internal static async Task<DeletionView> ReadAsync(PlatformDbContext db, string actor, string id, DateTimeOffset expiry, CancellationToken token)
    {
        if (await ClosedAccountSubject.ExistsAsync(db, id, token))
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        await RequireUnprotectedAsync(db, actor, id, token);
        var row = await db.Users.AsNoTracking().Where(user => user.Id == id)
            .Select(user => new { user.Id, user.UserName, user.IsEnabled, user.ConcurrencyStamp }).SingleOrDefaultAsync(token);
        if (row is null || row.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var details = new AccountStatus(id, row.UserName!, row.IsEnabled, expiry);
        if (!details.IsValid(id) || string.IsNullOrEmpty(row.ConcurrencyStamp))
        {
            throw new InvalidDataException();
        }
        return new(details, Version(row.Id, row.UserName, row.IsEnabled, row.ConcurrencyStamp));
    }

    /// <summary>Checks the same deletion-specific facts again on the native user being updated.</summary>
    internal static string Version(string id, string? name, bool enabled, string? stamp) =>
        UserProfileVersion.Create(ReviewDomain, JsonSerializer.Serialize(new
        {
            id,
            name,
            enabled,
            stamp
        }));

    /// <summary>Checks all ordinary-account protections under governance ownership, including during pending cleanup.</summary>
    internal static async Task RequireUnprotectedAsync(PlatformDbContext db, string actor, string id, CancellationToken token)
    {
        await UserProfileTarget.RequireUnprotectedAsync(db, actor, id, token);
        if (MachineClientRules.IsMachineSubject(id) || await db.Set<PilotManifest>().AnyAsync(row => row.UserId == id, token))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await MembershipTarget.RequireOrdinaryClaimsAsync(db, id, token);
    }

    /// <summary>Returns a bounded status even after the live profile has been physically removed.</summary>
    internal static async Task<DeletionStatusView> StatusAsync(PlatformDbContext db, string actor, string id, DateTimeOffset expiry,
        DateTimeOffset now, AccountDeletionRetention retention, CancellationToken token)
    {
        var job = await db.Set<AccountDeletionJob>().AsNoTracking().SingleOrDefaultAsync(row => row.SubjectId == id, token);
        if (job is null || job.SubjectId != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        return Observe(job, RetainedExpiry(job, expiry, now, retention));
    }

    /// <summary>Bounds publication by the completed job's configured retention deadline even before the worker physically prunes it.</summary>
    internal static DateTimeOffset RetainedExpiry(AccountDeletionJob job, DateTimeOffset expiry, DateTimeOffset now, AccountDeletionRetention retention)
    {
        if (job.State != AccountDeletionState.Completed)
        {
            return expiry;
        }
        if (retention.Expired(job.UpdatedAt, now))
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var limit = DateTimeOffset.FromUnixTimeSeconds(job.UpdatedAt).AddDays(retention.StatusRetentionDays);
        return limit < expiry ? limit : expiry;
    }

    /// <summary>Reads only the subject-bound job state and revision, without exposing actor IDs or the admission validator.</summary>
    internal static DeletionStatusView Observe(AccountDeletionJob job, DateTimeOffset expiry)
    {
        var state = job.State switch
        {
            AccountDeletionState.Pending => AccountDeletionRules.Pending,
            AccountDeletionState.Completed => AccountDeletionRules.Completed,
            AccountDeletionState.InterventionRequired => AccountDeletionRules.InterventionRequired,
            _ => throw new InvalidDataException()
        };
        if (job.Id == Guid.Empty || !UserProfileRules.IsId(job.SubjectId) || !UserProfileRules.IsId(job.OriginalActorId) ||
            !UserProfileRules.IsId(job.ActorId) || !UserProfileVersion.IsCanonical(job.AcceptedVersion) || job.Revision <= 0 ||
            job.AcceptedAt <= 0 || job.UpdatedAt < job.AcceptedAt)
        {
            throw new InvalidDataException();
        }
        var version = UserProfileVersion.Create(JobDomain, JsonSerializer.Serialize(new
        {
            job.Id,
            job.SubjectId,
            job.State,
            job.Revision
        }));
        return new(new(job.Id.ToString(IdFormat), job.SubjectId, state, expiry), version);
    }
}

/// <summary>Retains only the single account and exact deletion review precondition.</summary>
internal sealed record DeletionIntent(string Id, string Version);

/// <summary>Binds an explicit resumption to one paused job revision.</summary>
internal sealed record DeletionResumeIntent(string Id, string Version);

/// <summary>Pairs the deletion review with its own strong validator.</summary>
internal sealed record DeletionView(AccountStatus Details, string Version);

/// <summary>Pairs durable work status with its current revision-specific validator.</summary>
internal sealed record DeletionStatusView(AccountDeletionStatus Details, string Version);
