using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Governance;

/// <summary>Holds a single stored command for one transaction, binding discovery, consumption and audit to its original admission.</summary>
internal sealed class RolePermissionLease
{
    private readonly RolePermissionIntent original;
    internal RolePermissionCommand Command
    {
        get;
    }
    internal GovernanceRequest Request
    {
        get;
    }

    /// <summary>Reconstructs the only permitted command from one server-owned row.</summary>
    private RolePermissionLease(RolePermissionIntent row, RolePermissionCommand command)
    {
        original = row;
        Command = command;
        Request = command.Request();
    }

    /// <summary>Reads only an opaque handle for the same initiating user and source session, with no disclosure on mismatches.</summary>
    internal static async Task<RolePermissionLease?> FindAsync(PlatformDbContext db, string handle, JourneySessionCandidate candidate, long now, CancellationToken token)
    {
        if (!RolePermissionRules.IsHandle(handle))
        {
            return null;
        }
        var row = await RolePermissionIntents.Observations(db).SingleOrDefaultAsync(value => value.Handle == handle, token);
        if (row is null || row.Handle != handle || row.ActorId != candidate.UserId || now < row.CreatedAt || now >= row.ExpiresAt)
        {
            return null;
        }
        row.RequireTime(now);
        var command = Parse(row);
        return command.Origin.SessionId == candidate.SessionId ? new(row, command) : null;
    }

    /// <summary>Rejects malformed, oversized or noncanonical stored commands rather than defaulting a missing direction or selection.</summary>
    private static RolePermissionCommand Parse(RolePermissionIntent row)
    {
        try
        {
            var command = row.Payload.Length <= RolePermissionIntent.PayloadLength ? JsonSerializer.Deserialize<RolePermissionCommand>(row.Payload) : null;
            if (command is not { Origin: not null, Versions: not null, RoleName: not null, NativeBinding: not null } ||
                command.Origin.ActorId != row.ActorId || !RolePermissionIntents.Allowed(command.RoleName, command.Permission) ||
                JsonSerializer.Serialize(command) != row.Payload)
            {
                throw new FactorUnavailableException();
            }
            return command;
        }
        catch (JsonException) { throw new FactorUnavailableException(); }
    }

    /// <summary>Rejects a replaced, cancelled or expired row after acquiring the complete original lock plan.</summary>
    internal async Task<bool> IsPendingAsync(PlatformDbContext db, CeremonyTransaction transaction, long now)
    {
        transaction.RequireGovernance();
        transaction.RequireContext(db);
        original.RequireTime(now);
        var row = await RolePermissionIntents.Observations(db).SingleOrDefaultAsync(value => value.Handle == original.Handle, transaction.Token);
        return original.Matches(row);
    }

    /// <summary>Rejects changed native authorization, token or fixed registration and enforces the original deadline.</summary>
    internal async Task RequireSourceAsync(PlatformDbContext db, CeremonyTransaction transaction, CeremonyClock clock)
    {
        transaction.RequireContext(db);
        transaction.RequireGovernance();
        var now = clock.Now;
        original.RequireTime(now);
        if (!transaction.Plan.Profile)
        {
            throw new FactorUnavailableException();
        }
        if (await RolePermissionSource.ReadAsync(db, Command.Origin, now, original.ExpiresAt, transaction.Token) != Command.NativeBinding)
        {
            throw new RolePermissionOriginRejected();
        }
        original.RequireTime(clock.Now);
    }

    /// <summary>Checks the pending command's original unrenewable admission deadline at the same final clock sample as its governance proof.</summary>
    internal void RequireTime(long now) => original.RequireTime(now);

    /// <summary>Deletes exactly the still-current admitted command; rollback restores it if any subsequent commit guard fails.</summary>
    internal async Task ConsumeAsync(PlatformDbContext db, CeremonyTransaction transaction, CeremonyClock clock)
    {
        if (!await IsPendingAsync(db, transaction, clock.Now) ||
            await db.Set<RolePermissionIntent>().Where(row => row.Handle == original.Handle).ExecuteDeleteAsync(transaction.Token) != 1)
        {
            throw new FactorUnavailableException();
        }
        await RequireSourceAsync(db, transaction, clock);
    }

    /// <summary>Links the safe catalogue permission to the governance writer's one accepted role audit in the same transaction.</summary>
    internal RolePermissionAuditDetail AddAuditDetail(PlatformDbContext db)
    {
        var audit = db.ChangeTracker.Entries<SecurityAuditIntent>().Single(row => row.State == EntityState.Added).Entity;
        if (audit.ActorId != original.ActorId || audit.TargetId != Request.RoleId)
        {
            throw new FactorUnavailableException();
        }
        var detail = new RolePermissionAuditDetail { AuditId = audit.Id, Permission = Command.Permission, ReviewedAuthorityRevision = Command.Versions.AuthorityRevision };
        db.Add(detail);
        return detail;
    }

    /// <summary>Reconciles both persisted audit rows with the original admitted action before releasing the accepted mutation.</summary>
    internal async Task RequireEvidenceAsync(PlatformDbContext db, Guid id, CancellationToken token)
    {
        var detail = await db.Set<RolePermissionAuditDetail>().AsNoTracking().SingleAsync(row => row.AuditId == id, token);
        var audit = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == id, token);
        if (detail.Permission != Command.Permission || detail.ReviewedAuthorityRevision != Command.Versions.AuthorityRevision ||
            !GovernanceAudit.IsAccepted(audit, Request, original.ActorId))
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Returns only the reviewed display metadata; the handle and underlying credential evidence remain private.</summary>
    internal RolePermissionSelection Selection() => new(Command.RoleName, Command.Permission, Command.Add, original.ExpiresAt);
}
