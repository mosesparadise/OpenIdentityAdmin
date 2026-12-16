using System.Globalization;
using System.Security.Claims;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Binds a maximum-age request to the protected code, keeping the actual authentication time out of access tokens.</summary>
internal static class ManagedAuthenticationTime
{
    internal const string Marker = "oi_managed_age";

    /// <summary>Requires the original protected request digest and forbids any public destination for the marker.</summary>
    internal static bool Requested(ClaimsPrincipal principal, ManagedLoginInteraction row) =>
        principal.FindFirst(Marker) is { Type: Marker, ValueType: ClaimValueTypes.String } claim &&
        claim.Value == row.DemandDigest && claim.GetDestinations().IsEmpty;

    /// <summary>Adds a numeric original password timestamp only after the locked exchange has verified both factors.</summary>
    internal static long? Attach(ClaimsPrincipal principal, ManagedLoginInteraction row)
    {
        if (!Requested(principal, row))
        {
            return null;
        }
        var proof = row.PasswordVerifiedAt ?? throw ProtocolStorageOwner.Unavailable();
        return Attach(principal, proof);
    }

    /// <summary>Project only a verified original authentication time into the identity token.</summary>
    internal static long Attach(ClaimsPrincipal principal, long proof)
    {
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(OpenIddictConstants.Claims.AuthenticationTime,
            proof.ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64).SetDestinations(OpenIddictConstants.Destinations.IdentityToken));
        return proof;
    }

    /// <summary>Rejects unexpected disclosure, type or value changes and destination broadening before and after native preparation.</summary>
    internal static bool Matches(ClaimsPrincipal principal, long? expected, bool prepared)
    {
        var claim = principal.FindFirst(OpenIddictConstants.Claims.AuthenticationTime);
        return expected is null ? claim is null :
            claim is { Type: OpenIddictConstants.Claims.AuthenticationTime, ValueType: ClaimValueTypes.Integer64 } &&
            claim.Value == expected.Value.ToString(CultureInfo.InvariantCulture) &&
            (prepared ? claim.GetDestinations().IsEmpty : claim.GetDestinations().SequenceEqual([OpenIddictConstants.Destinations.IdentityToken], StringComparer.Ordinal));
    }
}
