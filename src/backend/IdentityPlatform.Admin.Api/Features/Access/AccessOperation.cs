using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Binds the exact selected identifier and reason to the live mutation receipt.</summary>
internal abstract record AccessCommand;

/// <summary>Restricts owned access writes to typed, freshly admitted operations.</summary>
internal abstract record AccessCommand<T> : AccessCommand
{
    /// <summary>Stages one mutation without owning commit or publication.</summary>
    internal abstract ValueTask<T> StageAsync(ProtocolStorageScope scope, string actor, DateTimeOffset deadline, CancellationToken token);
}

/// <summary>Withdraws only the named decision and its linked grants.</summary>
internal sealed record WithdrawOne(string Id, RevokeAccess Input) : AccessCommand<RevokedAccess>
{
    /// <summary>Preserves the stable revoked receipt on explicit repeat.</summary>
    internal override async ValueTask<RevokedAccess> StageAsync(ProtocolStorageScope scope, string actor, DateTimeOffset deadline, CancellationToken token)
    {
        if (!await ManagedWithdrawal.EndAsync(scope, actor, Id, Input.Reason, token))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status404NotFound);
        }
        return new(Id, AccessRoutes.Revoked, deadline);
    }
}

/// <summary>Freezes the idempotency key and complete confirmed subject intent together.</summary>
internal sealed record WithdrawSubject(Guid Key, SubjectRevocation Input) : AccessCommand<SubjectReview>
{
    /// <summary>Requires the same authorization for new jobs, replays and explicit recovery.</summary>
    internal override ValueTask<SubjectReview> StageAsync(ProtocolStorageScope scope, string actor, DateTimeOffset deadline, CancellationToken token) =>
        SubjectAdmission.StageAsync(scope, actor, Key, Input, deadline, token);
}

/// <summary>Owns fresh independently authorized withdrawal through commit, native cleanup and original publication bounds.</summary>
internal static class AccessOperation
{
    /// <summary>Accepts one explicit intent without automatic retries; duplicate recovery still requires current account/grant/MFA authority.</summary>
    internal static async Task<T> ExecuteAsync<T>(IServiceScopeFactory factory, ApiIdentity identity, AccessCommand<T> intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var result = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, intent, profile, budget, token));
            result.Authority.RequirePublication(clock, budget);
            return result.View;
        }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        catch (ApplicationMutationRejected rejected)
        {
            throw new ApplicationHttpRejected(rejected.Failure switch
            {
                ApplicationMutationFailure.Missing => StatusCodes.Status404NotFound,
                ApplicationMutationFailure.Stale or ApplicationMutationFailure.Duplicate or ApplicationMutationFailure.SameState => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status503ServiceUnavailable
            });
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Binds the immutable intent to one current API receipt; a repeated call requires fresh authorization.</summary>
    private static async ValueTask<Completed<T>> OwnedAsync<T>(ProtocolStorageScope scope, ApiIdentity identity, AccessCommand<T> intent,
        ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireWithdrawalAsync(scope, ownership, identity, intent, profile.Callback, token);
        var view = await intent.StageAsync(scope, identity.Subject, authority.Deadline, token);
        await authority.VerifyAsync(scope, intent, token);
        budget.RequireCurrent();
        authority.Consume(scope, intent, token);
        await transaction.CommitAsync(token);
        return new(view, authority);
    }

    /// <summary>Keeps the receipt bound to the original authority through disposal.</summary>
    private sealed record Completed<T>(T View, ApiMutationAuthority Authority);
}
