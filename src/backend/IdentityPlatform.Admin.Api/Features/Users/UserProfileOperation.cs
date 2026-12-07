using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Commits a native account mutation and its audit only while the original action permission and fresh-MFA receipt remains valid.</summary>
internal static class UserProfileOperation
{
    /// <summary>Keeps the original request budget across the transaction, commit, cleanup and bounded result publication.</summary>
    internal static async Task<(TView View, DateTimeOffset Expires)> ExecuteAsync<TIntent, TView>(IServiceScopeFactory factory, ApiIdentity identity,
        TIntent intent, ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget,
        Stage<TIntent, TView> stage, Action<TView>? verifyChoices = null) where TIntent : class
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var completed = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, intent, profile, budget, stage, verifyChoices, token));
            completed.Authority.RequirePublication(clock, budget);
            return (completed.View, completed.Authority.Deadline);
        }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Serializes governance changes with this admission and re-observes original authority before the one commit attempt.</summary>
    private static async ValueTask<Completed<TView>> OwnedAsync<TIntent, TView>(ProtocolStorageScope scope, ApiIdentity identity,
        TIntent intent, ApiResourceProfile profile, ApplicationReadBudget budget, Stage<TIntent, TView> stage, Action<TView>? verifyChoices, CancellationToken token) where TIntent : class
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireUserProfileAsync(scope, ownership, identity, intent, profile.Callback, token);
        var view = await stage(scope, intent, identity.Subject, Guid.NewGuid(), authority.Deadline, token);
        await authority.VerifyAsync(scope, intent, token);
        verifyChoices?.Invoke(view);
        budget.RequireCurrent();
        authority.Consume(scope, intent, token);
        await transaction.CommitAsync(token);
        return new(view, authority);
    }

    /// <summary>Stages a typed account change under the current native write lease.</summary>
    internal delegate ValueTask<TView> Stage<in TIntent, TView>(ProtocolStorageScope scope, TIntent intent, string actor, Guid correlation, DateTimeOffset expiry, CancellationToken token);

    /// <summary>Retains only safe output and original publication bounds across actual transaction disposal.</summary>
    private sealed record Completed<TView>(TView View, ApiMutationAuthority Authority);
}
