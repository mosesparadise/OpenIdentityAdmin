using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Binds the exact selected identifier and reason to the live mutation receipt.</summary>
internal sealed record AccessCommand(string Id, RevokeAccess Input);

/// <summary>Owns fresh independently authorized withdrawal through commit, native cleanup and original publication bounds.</summary>
internal static class AccessOperation
{
    /// <summary>Accepts one explicit intent without automatic retries; duplicate recovery still requires current account/grant/MFA authority.</summary>
    internal static async Task<RevokedAccess> ExecuteAsync(IServiceScopeFactory factory, ApiIdentity identity, AccessCommand intent,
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
        finally { await request.DrainAsync(); }
    }

    /// <summary>Binds the immutable intent to one current API receipt; a repeated call requires fresh authorization.</summary>
    private static async ValueTask<Completed> OwnedAsync(ProtocolStorageScope scope, ApiIdentity identity, AccessCommand intent,
        ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireWithdrawalAsync(scope, ownership, identity, intent, profile.Callback, token);
        if (!await ManagedWithdrawal.EndAsync(scope, identity.Subject, intent.Id, intent.Input.Reason, token))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status404NotFound);
        }
        await authority.VerifyAsync(scope, intent, token);
        var view = new RevokedAccess(intent.Id, AccessRoutes.Revoked, authority.Deadline);
        budget.RequireCurrent();
        authority.Consume(scope, intent, token);
        await transaction.CommitAsync(token);
        return new(view, authority);
    }

    /// <summary>Keeps the receipt bound to the original authority through disposal.</summary>
    private sealed record Completed(RevokedAccess View, ApiMutationAuthority Authority);
}
