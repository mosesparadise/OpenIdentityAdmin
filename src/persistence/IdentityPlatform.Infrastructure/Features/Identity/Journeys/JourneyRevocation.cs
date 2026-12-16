using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Journeys;

/// <summary>Invalidates all earlier local authority within the owning credential mutation transaction.</summary>
internal sealed class JourneyRevocation(PlatformDbContext database, TimeProvider? clock = null)
{
    /// <summary>Invalidates pre-change assertions independently of optional key availability or app state.</summary>
    internal async Task InvalidatePasskeysAsync(CeremonyTransaction transaction, CeremonyAccount account)
    {
        transaction.RequireContext(database);
        account.RequireCurrent(transaction);
        var through = (clock ?? TimeProvider.System).GetUtcNow().UtcTicks;
        await database.Set<AdministratorPasskey>().Where(row => row.UserId == account.User.Id && row.InvalidatedThrough < through)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.InvalidatedThrough, through), transaction.Token);
    }

    /// <summary>Preserves replay evidence and permanent bootstrap ownership while ending old sessions and interactions.</summary>
    internal async Task RevokeAsync(CeremonyTransaction transaction, CeremonyAccount account, Guid? preservedInteraction = null, bool initialEnrollment = false)
    {
        transaction.RequireContext(database);
        account.RequireCurrent(transaction);
        var userId = account.User.Id;
        if (!initialEnrollment)
        {
            if (!transaction.Plan.Governance)
            {
                throw new FactorUnavailableException();
            }
            await ConsentSuspension.RevokeAsync(database, userId, transaction.Token);
        }
        await InvalidatePasskeysAsync(transaction, account);
        await database.Set<AdministratorSession>().Where(row => row.UserId == userId && !row.Revoked)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true)
                .SetProperty(row => row.Revision, row => row.Revision + 1), transaction.Token);
        await AccountSessionRevocation.RevokeAsync(database, userId, (clock ?? TimeProvider.System).GetUtcNow().ToUnixTimeSeconds(), transaction.Token);
        await database.Set<AdministratorInteraction>().Where(row => row.UserId == userId && row.State == AdministratorPolicy.Pending && row.Id != preservedInteraction)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.State, AdministratorPolicy.Consumed)
                .SetProperty(row => row.StagedSeed, (string?)null)
                .SetProperty(row => row.Revision, row => row.Revision + 1), transaction.Token);
    }
}
