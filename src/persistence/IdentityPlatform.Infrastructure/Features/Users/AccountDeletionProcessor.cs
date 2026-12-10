using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Commits one restartable cleanup batch under fresh actor authority and the account issuance fence.</summary>
internal static class AccountDeletionProcessor
{
    private const string Paused = "UserDeletionPaused";

    /// <summary>Disposes every native scope before returning and never treats queue visibility as authorization.</summary>
    internal static async Task<bool> ExecuteAsync(IServiceScopeFactory factory, Guid jobId, TimeProvider clock, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => OwnedAsync(scope, jobId, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Serializes competing workers, resumption and privilege changes before observing the authoritative job.</summary>
    private static async ValueTask<bool> OwnedAsync(ProtocolStorageScope scope, Guid id, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var candidate = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<AccountDeletionJob>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == id, current), token);
        if (candidate?.State != AccountDeletionState.Pending)
        {
            return false;
        }
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, candidate.ActorId, token);
        var db = (PlatformDbContext)scope.Owner.Database;
        var job = await scope.Owner.RunAsync(async current =>
        {
            await PilotProtocolGate.AcquireAsync(db, current);
            return await db.Set<AccountDeletionJob>().SingleOrDefaultAsync(row => row.Id == id, current);
        }, token, write: true);
        if (job?.State != AccountDeletionState.Pending || JsonSerializer.Serialize(job) != JsonSerializer.Serialize(candidate))
        {
            return false;
        }
        var original = JsonSerializer.Serialize(job);
        await scope.Owner.RunAsync(current => new ValueTask(AccountDeletionAudit.RequireAdmissionAsync(db, job, current)), token);
        var allowed = await AllowsAsync(scope, ownership, job, token);
        var state = allowed ? await DecideAsync(scope, job.SubjectId, token) : AccountDeletionState.InterventionRequired;
        await RequireAsync(scope, job, original, token);
        await FinishAsync(scope, job, state, token);
        if (allowed && !await AllowsAsync(scope, ownership, job, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await transaction.CommitAsync(token);
        return true;
    }

    /// <summary>Requires a current usable administrator and stored deletion grant; lost authority pauses without releasing the username.</summary>
    private static ValueTask<bool> AllowsAsync(ProtocolStorageScope scope, ProtocolAdmissionOwnership ownership, AccountDeletionJob job,
        CancellationToken token) => ownership.RunAsync((PlatformDbContext)scope.Owner.Database, async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        if (ownership.UserId != job.ActorId || scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds() < job.UpdatedAt ||
            await AdministratorCurrentAccount.ReadAsync(db, job.ActorId, scope.Owner.Clock, current) is null)
        {
            return false;
        }
        var grants = await new GovernanceGrants(db).ReadProtocolAsync(ownership, current);
        if (!grants.Permissions(job.ActorId).Contains(AdministratorPermissions.DeleteUsers))
        {
            return false;
        }
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == job.SubjectId, current);
        var reserved = await db.Set<ClosedAccountSubject>().AsNoTracking().SingleOrDefaultAsync(row => row.SubjectId == job.SubjectId, current);
        if (reserved?.SubjectId != job.SubjectId || (job.State == AccountDeletionState.Completed ? user is not null :
            user is null || user.Id != job.SubjectId || user.IsEnabled))
        {
            return false;
        }
        try
        {
            await DeletionTarget.RequireUnprotectedAsync(db, job.ActorId, job.SubjectId, current);
        }
        catch (UserProfileRejected) { return false; }
        return true;
    }, token);

    /// <summary>Leaves the live disabled profile and username reservation until every finite native and issuer phase is empty.</summary>
    private static async Task<AccountDeletionState> DecideAsync(ProtocolStorageScope scope, string subject, CancellationToken token)
    {
        try
        {
            return await ProcessAsync(scope, subject, token);
        }
        catch (UserProfileRejected) { return AccountDeletionState.InterventionRequired; }
    }

    /// <summary>Removes only proved subject material; contradictory native ownership requires explicit intervention.</summary>
    private static async Task<AccountDeletionState> ProcessAsync(ProtocolStorageScope scope, string subject, CancellationToken token)
    {
        if (await AccountDeletionNative.RunAsync(scope, subject, token))
        {
            return AccountDeletionState.Pending;
        }
        return await scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            if (await AccountDeletionIssuer.RunAsync(db, subject, current))
            {
                return AccountDeletionState.Pending;
            }
            if (await AccountDeletionIdentity.RunAsync(db, subject, current))
            {
                return AccountDeletionState.Pending;
            }
            if (await AccountDeletionIdentity.HasWorkAsync(db, subject, current))
            {
                throw new UserProfileRejected(UserProfileFailure.Conflict);
            }
            using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
            var manager = scope.Services.GetRequiredService<UserProfileManager>();
            manager.RequireContext(db, current);
            var user = await manager.FindByIdAsync(subject);
            if (user is null || user.Id != subject || user.IsEnabled)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            if (!(await manager.DeleteAsync(user)).Succeeded)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            return AccountDeletionState.Completed;
        }, token, write: true);
    }

    /// <summary>Commits one sanitized completion or pause event with the exact job transition; partial batches only advance its revision.</summary>
    private static ValueTask FinishAsync(ProtocolStorageScope scope, AccountDeletionJob job, AccountDeletionState state, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            job.State = state;
            job.Revision = checked(job.Revision + 1);
            job.UpdatedAt = Math.Max(job.UpdatedAt, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds());
            var expected = JsonSerializer.Serialize(job);
            if (state != AccountDeletionState.Pending)
            {
                await IdentityChangeAudit.SaveAsync(db, job.ActorId, job.SubjectId, AccountDeletionJob.TargetType,
                    state == AccountDeletionState.Completed ? AccountDeletionJob.Completed : Paused, job.Id, job.UpdatedAt, current);
            }
            else
            {
                await db.SaveChangesAsync(current);
            }
            var saved = await db.Set<AccountDeletionJob>().AsNoTracking().SingleAsync(row => row.Id == job.Id, current);
            if (JsonSerializer.Serialize(job) != expected || JsonSerializer.Serialize(saved) != expected)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            await AccountDeletionAudit.RequireAdmissionAsync(db, job, current);
            if (state == AccountDeletionState.Completed && (await db.Users.AnyAsync(row => row.Id == job.SubjectId, current) ||
                await AccountDeletionNative.HasWorkAsync(db, job.SubjectId, current) || await AccountDeletionIssuer.HasWorkAsync(db, job.SubjectId, current) ||
                await AccountDeletionIdentity.HasWorkAsync(db, job.SubjectId, current)))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }, token, write: true);

    /// <summary>Rejects a changed or suppressed job before its next transition, including changes made by native save interceptors.</summary>
    private static ValueTask RequireAsync(ProtocolStorageScope scope, AccountDeletionJob job, string expected, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var saved = await scope.Owner.Database.Set<AccountDeletionJob>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == job.Id, current);
            if (JsonSerializer.Serialize(job) != expected || JsonSerializer.Serialize(saved) != expected)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }, token);
}
