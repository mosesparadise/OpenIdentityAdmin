using System.Collections.Immutable;
using System.Security.Claims;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Resolves only a current native family with matching original enrollment and a monotonically shrinking scope ceiling.</summary>
internal sealed record OfflineAuthority(OfflineSession Family, ManagedRegistration Registration, ManagedScopeDecision Policy,
    ImmutableArray<string> Effective, ManagedEmailProjection? Email, DateTimeOffset Expiration)
{
    internal ManagedScopeDecision Disclosure => Policy with
    {
        Granted = Effective.Remove(OpenIddictConstants.Scopes.OfflineAccess)
    };

    /// <summary>Acquire governance before account serialization. The signed credential alone cannot resurrect an expired interaction.</summary>
    internal static async ValueTask<OfflineAuthority?> ReadAsync(ProtocolStorageScope scope, ClaimsPrincipal principal,
        string client, string? requested, CancellationToken token, bool access = false, bool requireOpenId = true)
    {
        var id = principal.GetAuthorizationId();
        if (string.IsNullOrEmpty(id) || principal.GetPresenters() is not [var presenter] || presenter != client ||
            !principal.HasTokenType(access ? OpenIddictConstants.TokenTypeIdentifiers.AccessToken : OpenIddictConstants.TokenTypeIdentifiers.RefreshToken))
        {
            return null;
        }
        await ManagedRegistration.LockAsync(scope, token);
        var db = (PlatformDbContext)scope.Owner.Database;
        var family = await scope.Owner.RunAsync(async current => await db.Set<OfflineSession>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.AuthorizationId == id, current), token);
        if (family is null || family.AuthorizationId != id || principal.GetClaim(OpenIddictConstants.Claims.Subject) != family.UserId ||
            await ManagedRegistration.ReadAsync(scope, client, token) is not { Offline: true } registration ||
            registration.ApplicationId != family.ApplicationId)
        {
            return null;
        }
        await scope.Owner.RunAsync(current => new ValueTask(new CeremonyLocks(db)
            .AcquireAsync(new CeremonyLockPlan(false, false, [], [family.UserId]), current)), token, write: true);
        var policy = OfflineApproval.Policy(family);
        var effective = Narrow(family, policy, requested);
        if (effective.IsDefaultOrEmpty || access && requireOpenId && !effective.Contains(OpenIddictConstants.Scopes.OpenId) || !await scope.Owner.RunAsync(async current =>
            await OfflineApproval.CurrentAsync(db, family, registration, scope.Owner.Clock, current), token) ||
            !await ManagedScopePolicy.TryVerifyAsync(scope, client, policy, token))
        {
            return null;
        }
        return await BindAsync(scope, principal, family, registration, policy, effective, access, token);
    }

    /// <summary>Require native ownership and original scopes, then project only current consented data and resource destinations.</summary>
    private static async ValueTask<OfflineAuthority?> BindAsync(ProtocolStorageScope scope, ClaimsPrincipal principal, OfflineSession family,
        ManagedRegistration registration, ManagedScopeDecision policy, ImmutableArray<string> effective, bool access, CancellationToken token)
    {
        var original = OfflineApproval.Original(policy);
        var expires = await AdministratorNativeToken.ExpirationAsync(scope, principal, principal.GetTokenType()!, registration.ApplicationId, token);
        if (expires is null || expires.Value.ToUnixTimeSeconds() > family.ExpiresAt ||
            !principal.GetScopes().SequenceEqual(access ? effective : original, StringComparer.Ordinal) ||
            !await AuthorizedAsync(scope, family, original, token))
        {
            return null;
        }
        var result = new OfflineAuthority(family, registration, policy, effective, null, expires.Value);
        if (access ? !principal.GetAudiences().SequenceEqual(result.Disclosure.Resources, StringComparer.Ordinal) :
            principal.GetExpirationDate()?.ToUnixTimeSeconds() != family.ExpiresAt ||
            principal.GetClaim(ManagedDemand.SelectorClaim) is not { } selector || ManagedLoginRules.Digest(selector) != family.SelectorDigest ||
            principal.GetClaim(ManagedDemand.PolicyClaim) != ManagedLoginRules.Digest(family.Policy))
        {
            return null;
        }
        var email = await scope.Owner.RunAsync(async current => ManagedEmailProjection.Read(result.Disclosure,
            await ((PlatformDbContext)scope.Owner.Database).Users.AsNoTracking().SingleAsync(row => row.Id == family.UserId, current)), token);
        return result with
        {
            Email = email
        };
    }

    /// <summary>Allow only unique exact subsets. Omitting scope can never restore a previous disclosure.</summary>
    private static ImmutableArray<string> Narrow(OfflineSession family, ManagedScopeDecision policy, string? requested)
    {
        var original = OfflineApproval.Original(policy);
        var ceiling = family.Ceiling.Split(' ');
        var desired = requested?.Split(' ') ?? ceiling;
        var effective = original.Where(name => desired.Contains(name, StringComparer.Ordinal)).ToImmutableArray();
        return original.Where(name => ceiling.Contains(name, StringComparer.Ordinal)).SequenceEqual(ceiling, StringComparer.Ordinal) &&
            desired.Length == effective.Length && !desired.Except(ceiling, StringComparer.Ordinal).Any() ? effective : default;
    }

    /// <summary>Validate the exact independent authorization, preserving original grant scope across narrowed renewals.</summary>
    private static async ValueTask<bool> AuthorizedAsync(ProtocolStorageScope scope, OfflineSession family,
        ImmutableArray<string> original, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var row = await manager.FindByIdAsync(family.AuthorizationId!, token);
        return row is not null && await ProtocolStorageRows.ReloadAsync(scope, row, token) &&
            await manager.GetIdAsync(row, token) == family.AuthorizationId &&
            await manager.GetApplicationIdAsync(row, token) == family.ApplicationId &&
            await manager.GetSubjectAsync(row, token) == family.UserId &&
            await manager.HasTypeAsync(row, OpenIddictConstants.AuthorizationTypes.AdHoc, token) &&
            await manager.HasStatusAsync(row, OpenIddictConstants.Statuses.Valid, token) &&
            (await manager.GetScopesAsync(row, token)).ToHashSet(StringComparer.Ordinal).SetEquals(original);
    }
}
