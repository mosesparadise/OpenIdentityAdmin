using System.Data;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;

/// <summary>Owns cancellation, ordered locks and atomic audit; disposing an uncommitted ceremony rolls it back.</summary>
internal sealed class CeremonyTransaction : IAsyncDisposable
{
    private ManagedCeremonyLocks? borrowed;

    /// <summary>Creates an execution-local native lease; only the protocol owner can commit or dispose the actual transaction.</summary>
    internal static CeremonyTransaction BorrowManaged(ManagedCeremonyLocks locks, PlatformDbContext database, NativeOperation operation, CancellationToken token)
    {
        locks.Require(database);
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            return new(database, database.Database.CurrentTransaction!, operation.Enter(deadline.Token), deadline,
                locks.Plan, new CeremonyConnection(database), CeremonyMode.Managed)
            {
                borrowed = locks
            };
        }
        catch { deadline.Dispose(); throw; }
    }

    private readonly PlatformDbContext database;
    private readonly IDbContextTransaction transaction;
    private readonly IDisposable native;
    private readonly CancellationTokenSource deadline;
    private string? suspendedSubject;
    private bool completed;
    private bool disposed;
    private readonly CeremonyConnection connection;
    private readonly CeremonyMode mode;
    internal CeremonyLockPlan Plan
    {
        get;
    }
    internal CancellationToken Token => deadline.Token;

    /// <summary>Captures the transaction and operation lease after their lifetime owners have been created.</summary>
    private CeremonyTransaction(PlatformDbContext database, IDbContextTransaction transaction, IDisposable native,
        CancellationTokenSource deadline, CeremonyLockPlan plan, CeremonyConnection connection, CeremonyMode mode)
    {
        this.database = database;
        this.transaction = transaction;
        this.native = native;
        this.deadline = deadline;
        Plan = plan;
        this.connection = connection;
        this.mode = mode;
    }

    /// <summary>Opens one bounded transaction, discards clean stale tracking and acquires the entire declared lock set.</summary>
    internal static Task<CeremonyTransaction> OpenAsync(PlatformDbContext database, NativeOperation operation,
        CeremonyLockPlan plan, CancellationToken cancellationToken) => OpenCoreAsync(database, operation, plan, CeremonyMode.Authentication, cancellationToken);

    /// <summary>Owns only anonymous continuation admission; it cannot commit account or credential work.</summary>
    internal static Task<CeremonyTransaction> OpenContinuationAsync(PlatformDbContext database, NativeOperation operation,
        CancellationToken token) => OpenCoreAsync(database, operation, new CeremonyLockPlan(false, true, [], []), CeremonyMode.Continuation, token);

    /// <summary>Commits only one new continuation and its anonymous audit under the original bounded transaction.</summary>
    internal async Task CommitContinuationAsync(IssuerContinuation row, CeremonyClock clock)
    {
        RequireCurrent();
        var entries = database.ChangeTracker.Entries().ToArray();
        if (mode != CeremonyMode.Continuation || entries is not [var entry] || entry.State != EntityState.Added ||
            !ReferenceEquals(entry.Entity, row) || !IssuerContinuationPolicy.IsStart(row) ||
            !IssuerContinuationPolicy.Observe(row, clock.Now))
        {
            throw new FactorUnavailableException();
        }
        IssuerContinuationAudit.Add(database, row, attached: false);
        await database.SaveChangesAsync(Token);
        RequireContinuationTime(clock);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Explicitly selects metadata-only cleanup ownership; ordinary ceremonies cannot use its unaudited commit.</summary>
    internal static Task<CeremonyTransaction> OpenMaintenanceAsync(PlatformDbContext database, NativeOperation operation,
        CeremonyLockPlan plan, CancellationToken cancellationToken) => OpenCoreAsync(database, operation, plan, CeremonyMode.Maintenance, cancellationToken);

    /// <summary>Opens governance ownership; authentication and maintenance commits cannot complete this transaction.</summary>
    internal static Task<CeremonyTransaction> OpenGovernanceAsync(PlatformDbContext database, NativeOperation operation,
        CeremonyLockPlan plan, CancellationToken cancellationToken) => OpenCoreAsync(database, operation, plan, CeremonyMode.Governance, cancellationToken);

    /// <summary>Opens rollback-only API reads on a fresh context with governance, profile and exact account locks.</summary>
    internal static Task<CeremonyTransaction> OpenApiReadAsync(PlatformDbContext database, NativeOperation operation,
        string userId, CancellationToken token)
    {
        if (database.ChangeTracker.Entries().Any() || string.IsNullOrEmpty(userId))
        {
            throw new FactorUnavailableException();
        }
        return OpenCoreAsync(database, operation, new CeremonyLockPlan(true, false, [], [userId], profile: true), CeremonyMode.ApiRead, token);
    }

    /// <summary>Requires this exact rollback-only context and declared account; it confers no commit capability.</summary>
    internal void RequireApiRead(PlatformDbContext current, string userId)
    {
        RequireContext(current);
        if (mode != CeremonyMode.ApiRead || !Plan.Governance || !Plan.Profile || Plan.Users.Count != 1 || Plan.Users[0] != userId)
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Creates bounded connection and transaction lifetimes and releases every partially acquired resource on failure.</summary>
    private static async Task<CeremonyTransaction> OpenCoreAsync(PlatformDbContext database, NativeOperation operation,
        CeremonyLockPlan plan, CeremonyMode mode, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is not null || database.ChangeTracker.HasChanges())
        {
            throw new FactorUnavailableException();
        }
        database.ChangeTracker.Clear();
        var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(AdministratorPolicy.OperationSeconds));
        var connection = new CeremonyConnection(database);
        IDbContextTransaction? transaction = null;
        IDisposable? native = null;
        try
        {
            await connection.OpenAsync(deadline.Token);
            transaction = await database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, deadline.Token);
            native = operation.Enter(deadline.Token);
            await new CeremonyLocks(database).AcquireAsync(plan, deadline.Token);
            return new CeremonyTransaction(database, transaction, native, deadline, plan, connection, mode);
        }
        catch
        {
            await ReleaseAsync(database, native, transaction, connection, deadline);
            throw;
        }
    }

    /// <summary>Rejects use outside the original transaction or after commit, disposal or cancellation.</summary>
    internal void RequireCurrent()
    {
        if (completed || database.Database.CurrentTransaction?.TransactionId != transaction.TransactionId)
        {
            throw new FactorUnavailableException();
        }
        borrowed?.Require(database);
        Token.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects helper contexts that do not own this exact database transaction.</summary>
    internal void RequireContext(PlatformDbContext current)
    {
        RequireCurrent();
        if (!ReferenceEquals(database, current))
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Excludes metadata maintenance from all authentication capability creation and use.</summary>
    internal void RequireCeremony()
    {
        RequireCurrent();
        if (mode is not (CeremonyMode.Authentication or CeremonyMode.Managed))
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Allows shared locked account mechanisms while excluding metadata-only maintenance.</summary>
    internal void RequireAccountOperation()
    {
        RequireCurrent();
        if (mode is not (CeremonyMode.Authentication or CeremonyMode.Governance or CeremonyMode.Managed))
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Requires the dedicated governance mode and its singleton serialization boundary.</summary>
    internal void RequireGovernance()
    {
        RequireCurrent();
        if (mode != CeremonyMode.Governance || !Plan.Governance)
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Keep the revoking subject independent of the change tracker until the final audited save.</summary>
    internal async Task SuspendConsentAsync(string subject)
    {
        RequireCurrent();
        if (!Plan.Governance || !Plan.Users.Contains(subject, StringComparer.Ordinal) || suspendedSubject is not null)
        {
            throw new FactorUnavailableException();
        }
        await ConsentSuspension.RevokeAsync(database, subject, Token);
        suspendedSubject = subject;
    }

    /// <summary>Reconcile the durable marker before the final clock checks on each account-changing commit path.</summary>
    private Task RequireSuspensionAsync() => suspendedSubject is null
        ? Task.CompletedTask : ConsentSuspension.RequireCurrentAsync(database, suspendedSubject, Token);

    /// <summary>Commits a fixed audit event and all native/product writes before any caller may release authority.</summary>
    internal async Task CommitAsync(CeremonyEvent action, bool accepted, string userId, long now, CeremonyClock? clock = null)
    {
        RequireCurrent();
        if (mode != CeremonyMode.Authentication || !Plan.Users.Contains(userId, StringComparer.Ordinal))
        {
            throw new FactorUnavailableException();
        }
        CeremonyAudit.Add(database, action, accepted, userId, now);
        await database.SaveChangesAsync(Token);
        await RequireSuspensionAsync();
        RequireContinuationTime(clock);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Rechecks the short-lived passkey request and original session after the final audited write.</summary>
    internal async Task CommitPasskeyAsync(CeremonyEvent action, CeremonyAccount account, PasskeyTicket ticket,
        TimeProvider time, CeremonyClock clock, JourneySessionProof? source = null)
    {
        account.RequireCurrent(this);
        if (mode != CeremonyMode.Authentication || !Plan.Admission || (action == CeremonyEvent.PasskeyLogin
            ? source is not null : !Plan.Governance || source is null ||
                action is not (CeremonyEvent.PasskeyAdded or CeremonyEvent.PasskeyReplaced or CeremonyEvent.PasskeyRemoved)))
        {
            throw new FactorUnavailableException();
        }
        CeremonyAudit.Add(database, action, true, account.User.Id, clock.Now);
        await database.SaveChangesAsync(Token);
        await RequireSuspensionAsync();
        RequireCurrent();
        RequireContinuationTime(clock);
        if (!ticket.Current(time) || !clock.TryRead(account.Authentication, out var now))
        {
            throw new FactorUnavailableException();
        }
        source?.RequireTime(now);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Rechecks the original source lifetime after persistence and immediately before committing exact-session logout.</summary>
    internal async Task CommitLogoutAsync(string userId, long now, JourneySessionProof authority, CeremonyClock clock,
        JourneyLogoutDeadline? confirmation = null, Guid? relatedCorrelation = null)
    {
        RequireCurrent();
        if (mode != CeremonyMode.Authentication || !Plan.Users.Contains(userId, StringComparer.Ordinal))
        {
            throw new FactorUnavailableException();
        }
        CeremonyAudit.Add(database, CeremonyEvent.Logout, true, userId, now, relatedCorrelation);
        await database.SaveChangesAsync(Token);
        RequireCurrent();
        authority.RequireTime(clock.Now);
        confirmation?.RequireCurrent(clock.Now);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Checks original continuation expiry again after actual persistence and before commit; no delayed write may revive it.</summary>
    private void RequireContinuationTime(CeremonyClock? clock)
    {
        foreach (var entry in database.ChangeTracker.Entries<IssuerContinuation>())
        {
            if (clock is null || !IssuerContinuationPolicy.IsCurrent(entry.Entity, clock.Now))
            {
                throw new FactorUnavailableException();
            }
        }
    }

    /// <summary>Commits metadata-only maintenance without inventing an authentication or credential-change audit.</summary>
    internal async Task CommitMaintenanceAsync()
    {
        RequireCurrent();
        if (mode != CeremonyMode.Maintenance)
        {
            throw new FactorUnavailableException();
        }
        await database.SaveChangesAsync(Token);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Commits governance only through a private-factory capability that checks actual state and derives the accepted audit.</summary>
    internal async Task CommitGovernanceAsync(GovernanceCommit capability, CeremonyClock clock, RolePermissionLease? permission = null)
    {
        RequireGovernance();
        await capability.WriteAsync(database, this, clock.Now);
        var detail = permission?.AddAuditDetail(database);
        await database.SaveChangesAsync(Token);
        await RequireSuspensionAsync();
        if (permission is not null)
        {
            await permission.RequireEvidenceAsync(database, detail!.AuditId, Token);
            await permission.ConsumeAsync(database, this, clock);
        }
        var final = clock.Now;
        permission?.RequireTime(final);
        capability.RequireFinal(this, final);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Commits only deletion of the matched pending role permission command; account observations remain rollback-only.</summary>
    internal async Task CancelRolePermissionAsync(RolePermissionLease permission, CeremonyClock clock)
    {
        RequireGovernance();
        await permission.ConsumeAsync(database, this, clock);
        permission.RequireTime(clock.Now);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Persists an actual failed native attempt with its denial audit, retaining no verification or target-side effects.</summary>
    internal async Task CommitGovernanceDenialAsync(GovernanceDenial capability, CeremonyClock clock, RolePermissionLease? permission = null)
    {
        RequireGovernance();
        await capability.WriteAsync(database, this, clock.Now);
        await database.SaveChangesAsync(Token);
        if (permission is not null)
        {
            await permission.RequireSourceAsync(database, this, clock);
        }
        var final = clock.Now;
        permission?.RequireTime(final);
        capability.RequireFinal(this, final);
        await transaction.CommitAsync(Token);
        completed = true;
    }

    /// <summary>Releases native cancellation and rolls back uncommitted work without retaining stale tracked authority.</summary>
    public async ValueTask DisposeAsync()
    {
        if (disposed)
        {
            return;
        }
        disposed = true;
        completed = true;
        if (borrowed is not null)
        {
            try
            {
                native.Dispose();
            }
            finally { deadline.Dispose(); }
            return;
        }
        await ReleaseAsync(database, native, transaction, connection, deadline);
    }

    /// <summary>Releases every acquired owner even when a preceding rollback or connection restoration fails.</summary>
    internal static async ValueTask ReleaseAsync(PlatformDbContext database, IDisposable? native,
        IAsyncDisposable? transaction, IAsyncDisposable connection, CancellationTokenSource deadline)
    {
        try
        {
            native?.Dispose();
        }
        finally
        {
            try
            {
                if (transaction is not null)
                {
                    await transaction.DisposeAsync();
                }
            }
            finally
            {
                try
                {
                    await connection.DisposeAsync();
                }
                finally
                {
                    deadline.Dispose();
                    database.ChangeTracker.Clear();
                }
            }
        }
    }
}

internal enum CeremonyMode
{
    Authentication, Maintenance, Governance, Continuation, ApiRead, Managed
}
