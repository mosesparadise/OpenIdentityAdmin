using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Roles;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Commits a native role creation and its audit only while the original roles.write and fresh-MFA receipt remains valid.</summary>
internal static class RoleCreationOperation
{
    /// <summary>Keeps the original request budget across the transaction, commit, cleanup and bounded result publication.</summary>
    internal static async Task<CreatedRole> ExecuteAsync(IServiceScopeFactory factory, ApiIdentity identity,
        RoleCreation intent, ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var completed = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, intent, profile, budget, token));
            completed.Authority.RequirePublication(clock, budget);
            return completed.View with
            {
                ExpiresAt = completed.Authority.Deadline
            };
        }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Serializes governance changes with this admission and re-observes original authority before the one commit attempt.</summary>
    private static async ValueTask<Completed> OwnedAsync(ProtocolStorageScope scope, ApiIdentity identity,
        RoleCreation intent, ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireRoleAsync(scope, ownership, identity, intent, profile.Callback, token);
        var view = await RoleCreator.StageAsync(scope, intent, identity.Subject, authority.Deadline, token);
        await authority.VerifyAsync(scope, intent, token);
        budget.RequireCurrent();
        authority.Consume(scope, intent, token);
        await transaction.CommitAsync(token);
        return new(view, authority);
    }

    /// <summary>Retains only safe output and original publication bounds across actual transaction disposal.</summary>
    private sealed record Completed(CreatedRole View, ApiMutationAuthority Authority);
}
