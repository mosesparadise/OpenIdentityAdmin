using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.Applications;

/// <summary>Serializes preview and confirmation with governance, account changes and native grant revocation.</summary>
internal static class ConsentOperation
{
    /// <summary>Release a bounded projection only after the owned transaction and service scope have actually disposed.</summary>
    internal static async Task<(ConsentReview Output, string Version)> ExecuteAsync(IServiceScopeFactory factory, ApiIdentity identity,
        ConsentRequest intent, ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var result = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, intent, profile, budget, token));
            result.Authority.RequirePublication(clock, budget);
            var preview = intent.Change is { Confirmed: false } ? intent.Change : null;
            return (result.State.View(preview, result.Review, result.Authority.Deadline), result.State.Version);
        }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Readers roll back the lock-only transaction. Only the exact second confirmation can commit one decision.</summary>
    private static async ValueTask<Completed> OwnedAsync(ProtocolStorageScope scope, ApiIdentity identity, ConsentRequest intent,
        ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireConsentAsync(scope, ownership, identity, intent, profile.Callback, token);
        var db = (PlatformDbContext)scope.Owner.Database;
        if (intent.Change is { Subjects.Length: > 0 } change)
        {
            await LockAccountsAsync(scope, db, change.Subjects, token);
        }
        var state = await scope.Owner.RunAsync(async current =>
            await ConsentObservation.ReadAsync(db, intent, authority.Deadline, scope.Owner.Clock, current), token);
        var review = state.Review(intent, identity, authority.FactorVerifiedAt);
        if (intent.Change is { } proposed)
        {
            state.RequireEligible(proposed.Mode, scope.Owner.Clock);
        }
        if (intent.Change is { Confirmed: true } confirmed)
        {
            if (confirmed.Review != review)
            {
                throw new ApplicationHttpRejected(StatusCodes.Status412PreconditionFailed);
            }
            state = await ChangeAsync(scope, db, state, intent, identity.Subject, token);
            review = string.Empty;
        }
        await authority.VerifyAsync(scope, intent, token);
        budget.RequireCurrent();
        authority.Consume(scope, intent, token);
        if (intent.Change is { Confirmed: true })
        {
            state.RequireEligible(intent.Change.Mode, scope.Owner.Clock);
            await transaction.CommitAsync(token);
        }
        return new(state, review, authority);
    }

    /// <summary>Resolve and lock a bounded, ordinal set after the governance lock and dedicated permission check.</summary>
    private static async Task LockAccountsAsync(ProtocolStorageScope scope, PlatformDbContext db, string[] subjects, CancellationToken token)
    {
        var ids = await scope.Owner.RunAsync(async current => await db.Set<AdministratorAuthentication>().AsNoTracking()
            .Where(row => subjects.Contains(row.UserId)).Select(row => row.UserId).ToArrayAsync(current), token);
        if (!ids.Order(StringComparer.Ordinal).SequenceEqual(subjects.Order(StringComparer.Ordinal), StringComparer.Ordinal))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
        await scope.Owner.RunAsync(current => new ValueTask(new CeremonyLocks(db)
            .AcquireAsync(new CeremonyLockPlan(false, false, [], ids), current)), token, write: true);
    }

    /// <summary>Revoke all old families, save one decision and require final independent grant and registration evidence.</summary>
    private static async Task<ConsentObservation> ChangeAsync(ProtocolStorageScope scope, PlatformDbContext db, ConsentObservation state,
        ConsentRequest intent, string actor, CancellationToken token)
    {
        var batches = new List<GrantBatchCount>();
        GrantBatchCount batch;
        do
        {
            batch = await GrantNativeBatch.RevokeAsync(scope, intent.Id, token);
            batches.Add(batch);
        } while (batch.Authorizations != 0 || batch.Tokens != 0);
        var persisted = await scope.Owner.RunAsync(async current =>
            await ConsentPersistence.ApplyAsync(db, state, intent, actor, scope.Owner.Clock, current), token, write: true);
        foreach (var changed in batches)
        {
            await GrantNativeBatch.VerifyAsync(scope, intent.Id, changed, token);
        }
        return persisted;
    }

    private sealed record Completed(ConsentObservation State, string Review, ApiMutationAuthority Authority);
}
