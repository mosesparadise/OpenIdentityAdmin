using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Roles;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Prepares one immutable issuer command within the original management budget and governance transaction.</summary>
internal static class RolePermissionOperation
{
    /// <summary>Retains the request through commit, disposal and publication of the opaque handle and earliest expiry.</summary>
    internal static async Task<RolePermissionPending> PrepareAsync(IServiceScopeFactory factory, ApiIdentity identity,
        RolePermissionPreparation input, ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var request = new ProtocolStorageRequest(clock, budget.Token);
        try
        {
            var completed = await request.RunAsync(factory, (scope, token) => OwnedAsync(scope, identity, input, profile, budget, token));
            completed.Authority.RequirePublication(clock, budget);
            return completed.Pending;
        }
        catch (RolePermissionOriginRejected) { throw new ApplicationHttpRejected(StatusCodes.Status401Unauthorized); }
        catch (ApiMutationDenied denied) { throw new ApplicationHttpRejected(denied.Status); }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Acquires governance, profile and subject ownership, then rechecks the original dual authority before the single commit.</summary>
    private static async ValueTask<Completed> OwnedAsync(ProtocolStorageScope scope, ApiIdentity identity, RolePermissionPreparation input,
        ApiResourceProfile profile, ApplicationReadBudget budget, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var ownership = await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, identity.Subject, token);
        var authority = await ApiMutationAuthority.AcquireRolePermissionAsync(scope, ownership, identity, input, profile.Callback, token);
        var origin = new RolePermissionOrigin(identity.Subject, identity.Session, identity.TokenId, identity.AuthorizationId, profile.Callback);
        var pending = await StageAsync(scope, origin, input, authority.Deadline, token);
        await authority.VerifyAsync(scope, input, token);
        budget.RequireCurrent();
        if (pending.ExpiresAt > authority.Deadline || pending.ExpiresAt <= scope.Owner.Clock.GetUtcNow())
        {
            throw new ApiMutationDenied(StatusCodes.Status401Unauthorized);
        }
        authority.Consume(scope, input, token);
        await transaction.CommitAsync(token);
        return new(pending, authority);
    }

    /// <summary>Compares versions, validates one grant transition and persists only the immutable intent under the active write lease.</summary>
    private static ValueTask<RolePermissionPending> StageAsync(ProtocolStorageScope scope, RolePermissionOrigin origin,
        RolePermissionPreparation input, DateTimeOffset expiry, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var target = await RolePermissionTarget.ReadAsync(db, input.RoleId, expiry, current);
        var intent = await RolePermissionIntents.PrepareAsync(db, origin, target.Select(input), target.Review.RoleName,
            scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), expiry.ToUnixTimeSeconds(), current);
        return new RolePermissionPending(intent.Handle, DateTimeOffset.FromUnixTimeSeconds(intent.ExpiresAt));
    }, token, write: true);

    /// <summary>Keeps the safe receipt and verified deadline until real child scope disposal finishes.</summary>
    private sealed record Completed(RolePermissionPending Pending, ApiMutationAuthority Authority);
}
