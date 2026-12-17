using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.UserInfo;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Check the current native grant and token after the caller has acquired managed authority.</summary>
internal static class ManagedNativeGrant
{
    /// <summary>Reject ambiguous subjects and client IDs before resolving the persisted approval.</summary>
    internal static string? Scalar(ClaimsPrincipal principal, string type)
    {
        const int Ambiguous = 2;
        return principal.FindAll(type).Take(Ambiguous).ToArray() is [var claim] &&
            claim.Type == type && claim.ValueType == ClaimValueTypes.String ? claim.Value : null;
    }

    /// <summary>Require the same issued scopes for direct access, with narrowed offline scope checks owned by offline authority.</summary>
    internal static ValueTask<DateTimeOffset?> AccessAsync(ProtocolStorageScope scope, ClaimsPrincipal principal, ManagedRegistration registration,
        CancellationToken token, bool offline = false) =>
        ReadAsync(scope, principal, registration, OpenIddictConstants.TokenTypeIdentifiers.AccessToken, offline ? null : principal.GetScopes(), token);

    /// <summary>Match the native ID token to the actual scopes of its original authorization.</summary>
    internal static ValueTask<DateTimeOffset?> HintAsync(ProtocolStorageScope scope, ClaimsPrincipal principal, ManagedRegistration registration,
        IEnumerable<string> scopes, CancellationToken token) =>
        ReadAsync(scope, principal, registration, OpenIddictConstants.TokenTypeIdentifiers.IdentityToken, scopes, token);

    /// <summary>Reloads both native token and authorization status after lock acquisition; cryptographic validation alone cannot establish current grant state.</summary>
    private static async ValueTask<DateTimeOffset?> ReadAsync(ProtocolStorageScope scope, ClaimsPrincipal principal, ManagedRegistration registration,
        string type, IEnumerable<string>? scopes, CancellationToken token)
    {
        var expiration = await AdministratorNativeToken.ExpirationAsync(scope, principal, type, registration.ApplicationId, token);
        var tokens = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var entry = await tokens.FindByIdAsync(principal.GetTokenId()!, token);
        if (expiration is null || entry is null || !await tokens.HasStatusAsync(entry, OpenIddictConstants.Statuses.Valid, token))
        {
            return null;
        }
        var authorizations = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var authorization = await authorizations.FindByIdAsync(principal.GetAuthorizationId()!, token);
        return authorization is not null && await ProtocolStorageRows.ReloadAsync(scope, authorization, token) &&
            await authorizations.GetIdAsync(authorization, token) == principal.GetAuthorizationId() &&
            await authorizations.GetApplicationIdAsync(authorization, token) == registration.ApplicationId &&
            await authorizations.GetSubjectAsync(authorization, token) == principal.GetClaim(OpenIddictConstants.Claims.Subject) &&
            await authorizations.HasStatusAsync(authorization, OpenIddictConstants.Statuses.Valid, token) &&
            await authorizations.HasTypeAsync(authorization, OpenIddictConstants.AuthorizationTypes.AdHoc, token) &&
            (scopes is null || (await authorizations.GetScopesAsync(authorization, token)).SequenceEqual(scopes, StringComparer.Ordinal))
            ? UserInfoLifetime.Bound(principal, expiration.Value, scope.Owner.Clock.GetUtcNow()) : null;
    }
}
