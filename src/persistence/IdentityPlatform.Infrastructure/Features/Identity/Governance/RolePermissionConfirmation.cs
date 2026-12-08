using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Governance;

/// <summary>Accepts only the opaque locator of an API-admitted role change on the matching issuer account session.</summary>
internal sealed class RolePermissionConfirmation(PlatformDbContext db, NativeOperation operation, GovernanceDiscovery discovery, GovernanceGrants grants,
    GovernanceUsability usability, UserManager<PlatformUser> users, CeremonyClock clock, GovernanceService governance)
{
    /// <summary>Discloses the immutable selection only under the current original source, grant and version.</summary>
    internal Task<RolePermissionSelection?> ReadAsync(string handle, JourneySessionCandidate candidate, CancellationToken token) =>
        RunAsync<RolePermissionSelection?>(handle, candidate, checkVersion: true, null, (lease, _) => Task.FromResult<RolePermissionSelection?>(lease.Selection()), token);

    /// <summary>Invalidates the shared command even if another tab retained an older form. A stale role version cannot prevent cancellation.</summary>
    internal Task<bool> CancelAsync(string handle, JourneySessionCandidate candidate, CancellationToken token) =>
        RunAsync(handle, candidate, checkVersion: false, false, async (lease, transaction) =>
        {
            await transaction.CancelRolePermissionAsync(lease, clock);
            return true;
        }, token);

    /// <summary>Binds freshly entered native credentials to the server-loaded selection and its one-shot governance transition.</summary>
    internal Task<GovernanceOutcome> ExecuteAsync(string handle, JourneySessionCandidate candidate, string password, string code, CancellationToken token) =>
        RunAsync(handle, candidate, checkVersion: true, GovernanceOutcome.Denied, (lease, transaction) =>
            governance.ExecuteLockedAsync(transaction, lease.Request, candidate, password, code, lease), token);

    /// <summary>Shares one admission deadline and locks the original role witnesses, protocol profile and actor before inspecting or consuming a command.</summary>
    private async Task<T> RunAsync<T>(string handle, JourneySessionCandidate candidate, bool checkVersion, T rejected,
        Func<RolePermissionLease, CeremonyTransaction, Task<T>> action, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(AdministratorPolicy.OperationSeconds));
        var lease = await RolePermissionLease.FindAsync(db, handle, candidate, clock.Now, deadline.Token);
        if (lease is null)
        {
            return rejected;
        }
        var discovered = await discovery.DiscoverAsync(candidate.UserId, lease.Request, deadline.Token);
        var plan = new CeremonyLockPlan(true, false, [], discovered.Users.ToArray(), profile: true);
        try
        {
            await using var transaction = await CeremonyTransaction.OpenGovernanceAsync(db, operation, plan, deadline.Token);
            await discovery.RequireUnchangedAsync(transaction, candidate.UserId, lease.Request);
            if (!await lease.IsPendingAsync(db, transaction, clock.Now) || !await EligibleAsync(transaction, candidate, lease, checkVersion))
            {
                return rejected;
            }
            await lease.RequireSourceAsync(db, transaction, clock);
            return await action(lease, transaction);
        }
        catch (RolePermissionOriginRejected) { return rejected; }
    }

    /// <summary>Checks the same active issuer identity, both persisted grants, specialist classification and reviewed role state.</summary>
    private async Task<bool> EligibleAsync(CeremonyTransaction transaction, JourneySessionCandidate candidate, RolePermissionLease lease, bool checkVersion)
    {
        var actor = await CeremonyAccount.LoadAsync(db, transaction, candidate.UserId);
        if (!await usability.IsEligibleAsync(transaction, actor) || await JourneySessionProof.ReadAsync(db, users, clock, transaction, actor, candidate) is null)
        {
            return false;
        }
        var command = lease.Command;
        var view = await grants.ReadAsync(transaction, command.RoleId);
        if (!GovernancePermissions.Required(lease.Request.Action).IsSubsetOf(view.Permissions(candidate.UserId)) || view.ReservedName(command.RoleId) != command.RoleName)
        {
            return false;
        }
        if (!checkVersion)
        {
            return true;
        }
        var revision = await db.Set<AdministratorGovernance>().Where(row => row.Id == GovernanceLimits.Singleton).Select(row => row.AuthorityRevision).SingleAsync(transaction.Token);
        return revision == command.Versions.AuthorityRevision && view.Stamps[command.RoleId] == command.Versions.RoleStamp &&
            view.HasGrant(command.RoleId, command.Permission) != command.Add;
    }
}
