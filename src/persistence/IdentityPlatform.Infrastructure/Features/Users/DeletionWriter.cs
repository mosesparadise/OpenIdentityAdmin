using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Admits one irreversible closure and allows an authorized operator to reclaim the same paused job.</summary>
internal static class DeletionWriter
{
    /// <summary>Serializes closure with issuer writes and reconciles an original accepted request under fresh caller authority.</summary>
    internal static ValueTask<AccountDeletionStatus> StageAsync(ProtocolStorageScope scope, DeletionIntent intent, string actor,
        Guid correlation, DateTimeOffset deadline, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        await PilotProtocolGate.AcquireAsync(db, current);
        var existing = await db.Set<AccountDeletionJob>().AsNoTracking().SingleOrDefaultAsync(row => row.SubjectId == intent.Id, current);
        if (existing is not null)
        {
            var expiry = RetainedExpiry(scope, existing, deadline);
            if (existing.SubjectId != intent.Id || existing.OriginalActorId != actor || existing.AcceptedVersion != intent.Version)
            {
                throw new UserProfileRejected(UserProfileFailure.Stale);
            }
            return DeletionTarget.Observe(existing, expiry).Details;
        }
        var review = await DeletionTarget.ReadAsync(db, actor, intent.Id, deadline, current);
        if (review.Version != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        using var active = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(db, current);
        var original = await BlockAsync(db, manager, intent, current);
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        var job = new AccountDeletionJob
        {
            SubjectId = intent.Id,
            Id = correlation,
            OriginalActorId = actor,
            ActorId = actor,
            AcceptedVersion = review.Version,
            AcceptedAt = now,
            UpdatedAt = now,
            Revision = 1,
            State = AccountDeletionState.Pending
        };
        db.Add(new ClosedAccountSubject { SubjectId = intent.Id });
        db.Add(job);
        var status = await SaveAsync(db, job, AccountDeletionJob.Accepted, now, deadline, current);
        await RequireBlockedAsync(db, intent.Id, original, current);
        await DeletionTarget.RequireUnprotectedAsync(db, actor, intent.Id, current);
        return status;
    }, token, write: true);

    /// <summary>Rotates both native stamps even for an already disabled subject and invalidates its one live recovery generation.</summary>
    private static async Task<PropertyValues> BlockAsync(PlatformDbContext db, UserProfileManager manager, DeletionIntent intent, CancellationToken token)
    {
        var subject = intent.Id;
        var user = await manager.FindByIdAsync(subject);
        if (user is null || user.Id != subject)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        if (DeletionTarget.Version(subject, user.UserName, user.IsEnabled, user.ConcurrencyStamp) != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        var before = db.Entry(user).CurrentValues.Clone();
        await manager.DisableAsync(user);
        var recovery = await db.Set<RecoveryRequest>().SingleOrDefaultAsync(row => row.UserId == subject, token);
        if (recovery is not null)
        {
            if (recovery.UserId != subject)
            {
                throw new InvalidDataException();
            }
            db.Remove(recovery);
        }
        return before;
    }

    /// <summary>Verifies the persisted denial of use without touching grant and session backlogs on the admission path.</summary>
    private static async Task RequireBlockedAsync(PlatformDbContext db, string id, PropertyValues before, CancellationToken token)
    {
        var saved = await db.Users.AsNoTracking().SingleAsync(row => row.Id == id, token);
        var after = db.Entry(saved).CurrentValues;
        foreach (var field in before.Properties)
        {
            var valid = field.Name switch
            {
                nameof(saved.IsEnabled) => !saved.IsEnabled,
                nameof(saved.SecurityStamp) or nameof(saved.ConcurrencyStamp) => after[field] is string { Length: > 0 } && !Equals(before[field], after[field]),
                _ => Equals(before[field], after[field])
            };
            if (!valid)
            {
                throw new InvalidDataException();
            }
        }
        if (!await ClosedAccountSubject.ExistsAsync(db, id, token) ||
            await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, token))
        {
            throw new InvalidDataException();
        }
    }

    /// <summary>Requires the exact paused revision and a still-protected disabled profile before changing the responsible actor.</summary>
    internal static ValueTask<AccountDeletionStatus> ResumeAsync(ProtocolStorageScope scope, DeletionResumeIntent intent, string actor,
        Guid correlation, DateTimeOffset deadline, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var job = await db.Set<AccountDeletionJob>().SingleOrDefaultAsync(row => row.SubjectId == intent.Id, current);
        if (job is null || job.SubjectId != intent.Id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var expiry = RetainedExpiry(scope, job, deadline);
        if (DeletionTarget.Observe(job, expiry).Version != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        if (job.State != AccountDeletionState.InterventionRequired ||
            !await db.Users.AnyAsync(row => row.Id == intent.Id && !row.IsEnabled, current))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        await DeletionTarget.RequireUnprotectedAsync(db, actor, intent.Id, current);
        job.ActorId = actor;
        job.State = AccountDeletionState.Pending;
        job.UpdatedAt = Math.Max(job.UpdatedAt, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds());
        job.Revision = checked(job.Revision + 1);
        return await SaveAsync(db, job, AccountDeletionJob.Resumed, job.UpdatedAt, deadline, current);
    }, token, write: true);

    /// <summary>Uses the configured retention window on reconciliation and resume as well as on status reads.</summary>
    private static DateTimeOffset RetainedExpiry(ProtocolStorageScope scope, AccountDeletionJob job, DateTimeOffset deadline) =>
        DeletionTarget.RetainedExpiry(job, deadline, scope.Owner.Clock.GetUtcNow(), scope.Services.GetRequiredService<IOptions<AccountDeletionRetention>>().Value);

    /// <summary>Checks all durable job fields independently of tracked state and ties the accepted audit to its stable job ID.</summary>
    private static async Task<AccountDeletionStatus> SaveAsync(PlatformDbContext db, AccountDeletionJob job, string action,
        long now, DateTimeOffset deadline, CancellationToken token)
    {
        var expected = db.Entry(job).CurrentValues.Clone();
        var subject = job.SubjectId;
        await IdentityChangeAudit.SaveAsync(db, job.ActorId, subject, AccountDeletionJob.TargetType, action, job.Id, now, token);
        var saved = await db.Set<AccountDeletionJob>().AsNoTracking().SingleAsync(row => row.SubjectId == subject, token);
        var persisted = db.Entry(saved).CurrentValues;
        if (expected.Properties.Any(field => !Equals(expected[field], persisted[field])))
        {
            throw new InvalidDataException();
        }
        return DeletionTarget.Observe(saved, deadline).Details;
    }
}
