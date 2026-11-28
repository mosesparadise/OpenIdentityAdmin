using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Devices;

/// <summary>Checks native device issuance and redemption against the original issuer, registered application and confirmed human identity.</summary>
internal static class DeviceTokenBinding
{
    /// <summary>Requires both code references, the original lifetime bound and the issuer's verification address before storing the pair.</summary>
    internal static ClaimsPrincipal RequireIssuedUserCode(OpenIddictServerEvents.ProcessSignInContext issued, Uri issuer)
    {
        if (issued.UserCodePrincipal is not { } user || string.IsNullOrEmpty(issued.Response.DeviceCode) || string.IsNullOrEmpty(issued.Response.UserCode) ||
            issued.Response.ExpiresIn is not (> 0 and <= DevicePollingWindow.LifetimeSeconds) || issued.Response.VerificationUri != new Uri(issuer, DeviceNative.VerificationPath).AbsoluteUri)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return user;
    }

    /// <summary>Checks the signed token responses, their subjects, resources and disclosure against the account's approved principal.</summary>
    internal static void RequireIssuedTokens(OpenIddictServerEvents.ProcessSignInContext issued, ClaimsPrincipal source, string subject, ManagedEmailProjection? email)
    {
        if (string.IsNullOrEmpty(issued.Response.AccessToken) || issued.Response.RefreshToken is not null || issued.Response.AccessToken != issued.AccessToken ||
            string.IsNullOrEmpty(issued.IdentityToken) || issued.Response.IdToken != issued.IdentityToken ||
            issued.AccessTokenPrincipal?.GetClaim(OpenIddictConstants.Claims.Subject) != source.GetClaim(OpenIddictConstants.Claims.Subject) ||
            !issued.AccessTokenPrincipal!.GetAudiences().ToHashSet(StringComparer.Ordinal).SetEquals(source.GetResources()) ||
            issued.IdentityTokenPrincipal is not { } identity || identity.GetClaim(OpenIddictConstants.Claims.Subject) != subject ||
            !ManagedEmailClaims.Matches(issued.AccessTokenPrincipal!, null, destinations: false) || !ManagedEmailClaims.Matches(identity, email, destinations: false))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Returns the original live cutoff only for a granted device principal matching the stored decision and current registration.</summary>
    internal static DateTimeOffset? ApprovedExpiry(ManagedLoginInteraction row, ApplicationPolicy registration, string client, ClaimsPrincipal device, DateTimeOffset now)
    {
        if (row is not { State: ManagedLoginState.DeviceApproved, UserId: not null } ||
            row.ApplicationId != registration.ApplicationId || row.ApplicationRevision != registration.Revision ||
            row.AuthorizationId is null || row.AuthorizationId != device.GetAuthorizationId() || row.UserId != device.GetClaim(OpenIddictConstants.Claims.Subject) || device.GetPresenters() is not [var presenter] || presenter != client ||
            device.GetExpirationDate() is not { } expiry || expiry.ToUnixTimeSeconds() != row.NativeDependencyExpiresAt ||
            expiry <= now)
        {
            return null;
        }
        return expiry;
    }
}
