using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.ConfigurationHealth;

/// <summary>Own the full interactive evaluation and audit write under live administrator authority.</summary>
internal static class EvaluationOperation
{
    /// <summary>Publish only after the owned scope has disposed. A failed response never replays the check.</summary>
    internal static async Task<DateTimeOffset> ExecuteAsync(IServiceScopeFactory factory, ApiIdentity identity,
        EvaluationRequest command, ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var authority = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, command, profile, budget, token));
            authority.RequirePublication(clock, budget);
            return authority.Deadline;
        }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        catch (DbUpdateConcurrencyException) { throw new ApplicationHttpRejected(StatusCodes.Status412PreconditionFailed); }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Hold governance and account ownership across both observations, staged results and independent evidence verification.</summary>
    private static async ValueTask<ApiMutationAuthority> OwnedAsync(ProtocolStorageScope scope, ApiIdentity identity, EvaluationRequest command,
        ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireEvaluationAsync(scope, ownership, identity, command, profile.Callback, token);
        var db = (PlatformDbContext)scope.Owner.Database;
        var result = await scope.Owner.RunAsync(async current =>
        {
            var outcome = await ConfigurationEvaluation.StageAsync(db, command, scope.Owner.Clock, current);
            if (outcome == EvaluationOutcome.Staged)
            {
                await EvaluationAudit.SaveAsync(db, command, identity.Subject, current);
            }
            return outcome;
        }, token, write: true);
        RequireStaged(result);
        await authority.VerifyAsync(scope, command, token);
        budget.RequireCurrent();
        authority.Consume(scope, command, token);
        await transaction.CommitAsync(token);
        return authority;
    }

    /// <summary>Only a staged and verified change may reach commit. Keep absent and retired records indistinguishable.</summary>
    internal static void RequireStaged(EvaluationOutcome outcome)
    {
        if (outcome != EvaluationOutcome.Staged)
        {
            throw new ApplicationHttpRejected(outcome switch
            {
                EvaluationOutcome.Unavailable => StatusCodes.Status404NotFound,
                EvaluationOutcome.Stale => StatusCodes.Status412PreconditionFailed,
                EvaluationOutcome.Busy => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status503ServiceUnavailable
            });
        }
    }
}
