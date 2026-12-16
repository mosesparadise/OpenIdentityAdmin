using System.Security.Claims;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Owns only successor generation after a committed consumption. No interaction or browser credential can authorize renewal.</summary>
internal sealed class OfflineIssuance(ProtocolStorageScope scope, OpenIddictServerEvents.ProcessSignInContext context, OfflineRedemption receipt)
{
    private const string Account = "account", Application = "application", Accepted = "accepted", Renewed = "managed-offline-renewed";
    private OfflineAuthority authority = null!;
    private ManagedIssuanceProof? proof;
    private ManagedNativeBudget budget;
    private long cutoff;
    private long maximum;
    private bool Rotating => authority.Effective.Contains(Scopes.OfflineAccess);
    private bool Identity => authority.Effective.Contains(Scopes.OpenId);
    private int Count => 1 + (Identity ? 1 : 0) + (Rotating ? 1 : 0);

    /// <summary>Recompute effective disclosure only after acquiring current locks in the new epoch.</summary>
    internal async ValueTask OpenAsync(CancellationToken token)
    {
        authority = await receipt.OpenAsync(scope, context, token);
        var registration = await authority.Registration.ObserveAsync(scope, token);
        var principal = context.Principal ?? throw ProtocolStorageOwner.Unavailable();
        if (principal.GetAuthorizationId() != authority.Family.AuthorizationId || principal.GetClaim(Claims.Subject) != authority.Family.UserId)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        principal.SetScopes(authority.Effective).SetResources(authority.Disclosure.Resources);
        if (Identity)
        {
            ManagedEmailClaims.Attach(principal, authority.Email);
            ManagedAuthenticationTime.Attach(principal, authority.Family.PasswordVerifiedAt);
        }
        maximum = Math.Min(checked(registration.ObservedAt + ManagedLoginRules.LifetimeSeconds), authority.Family.ExpiresAt);
        ProtocolStorageAmbient.Current!.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(maximum));
    }

    /// <summary>Reserve precisely the access, identity and optional replacement rows before the first native write.</summary>
    internal async ValueTask ReserveAsync(CancellationToken token)
    {
        if (proof is not null || !context.GenerateAccessToken || !context.IncludeAccessToken || context.GenerateIdentityToken != Identity ||
            context.IncludeIdentityToken != Identity || context.GenerateRefreshToken != Rotating || context.IncludeRefreshToken != Rotating ||
            context.GenerateDeviceCode || context.GenerateAuthorizationCode || context.GenerateRequestToken || context.GenerateIssuedToken ||
            context.GenerateUserCode || context.IncludeUserCode || context.IncludeDeviceCode || context.IncludeAuthorizationCode ||
            context.IncludeRequestToken || context.IncludeIssuedToken)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        cutoff = Math.Max(0, ManagedLoginRules.Observe(scope.Owner.Clock, authority.Family.ObservedAt) -
            (long)Math.Ceiling(context.Options.TokenValidationParameters.ClockSkew.TotalSeconds));
        budget = await ManagedNativeBudget.ReadAsync(scope, cutoff, token);
        if (budget.Tokens < 0 || budget.Tokens > ManagedLoginRules.TokenLimit - Count ||
            budget.Authorizations > ManagedLoginRules.AuthorizationLimit || budget.Requests > ManagedLoginRules.RequestLimit ||
            budget.LiveRequests > ManagedLoginRules.LiveLimit)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        proof = new(scope, context, string.Empty, RequirePrepared);
    }

    /// <summary>Keep the refresh credential at its original scope. Narrow both resource and access-token authority permanently.</summary>
    internal void Bound()
    {
        var prepared = Identity ? new[] { context.AccessTokenPrincipal, context.IdentityTokenPrincipal } : [context.AccessTokenPrincipal];
        foreach (var principal in prepared)
        {
            if (principal?.GetExpirationDate() is not { } expires)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            principal.SetExpirationDate(DateTimeOffset.FromUnixTimeSeconds(Math.Min(maximum, expires.ToUnixTimeSeconds())));
        }
        if (Rotating)
        {
            context.RefreshTokenPrincipal!.SetScopes(OfflineApproval.Original(authority.Policy))
                .SetExpirationDate(DateTimeOffset.FromUnixTimeSeconds(authority.Family.ExpiresAt));
        }
    }

    /// <summary>Require private linkage and exact permitted signed projections before and after native cryptography.</summary>
    private void RequirePrepared(ClaimsPrincipal principal, string type)
    {
        receipt.Require(context);
        var family = authority.Family;
        var valid = type switch
        {
            TokenTypeIdentifiers.AccessToken => ManagedPreparedPrincipal.Access(context, principal, authority.Disclosure),
            TokenTypeIdentifiers.IdentityToken => ManagedPreparedPrincipal.Identity(context, principal, authority.Email, family.PasswordVerifiedAt),
            TokenTypeIdentifiers.RefreshToken => Rotating && principal.GetExpirationDate()?.ToUnixTimeSeconds() == family.ExpiresAt &&
                principal.GetScopes().SequenceEqual(OfflineApproval.Original(authority.Policy), StringComparer.Ordinal) &&
                principal.GetPresenters() is [var client] && client == context.ClientId &&
                principal.GetClaim(ManagedDemand.SelectorClaim) == ManagedConsumption.Original(context)!.GetClaim(ManagedDemand.SelectorClaim) &&
                principal.GetClaim(ManagedDemand.PolicyClaim) == ManagedLoginRules.Digest(family.Policy),
            _ => false
        };
        if (!valid || !ManagedPrincipal.MultiplicityValid(principal) || principal.GetClaim(Claims.Subject) != family.UserId ||
            principal.GetAuthorizationId() != family.AuthorizationId || principal.GetExpirationDate() is not { } expires ||
            expires <= scope.Owner.Clock.GetUtcNow() || type != TokenTypeIdentifiers.RefreshToken && expires.ToUnixTimeSeconds() > maximum ||
            !context.Principal!.GetScopes().SequenceEqual(authority.Effective, StringComparer.Ordinal))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Save the reduced ceiling and witness in the same transaction as the generated native entries.</summary>
    internal async ValueTask CommitAsync(CancellationToken token)
    {
        var current = await receipt.OpenAsync(scope, context, token);
        if (current.Email != authority.Email || !current.Effective.SequenceEqual(authority.Effective, StringComparer.Ordinal))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await scope.Owner.RunAsync(currentToken => SaveAsync(current.Family, currentToken), token, write: true);
        var actual = await ManagedNativeBudget.ReadAsync(scope, cutoff, token);
        if (actual.Tokens != budget.Tokens + Count || actual.Authorizations != budget.Authorizations || actual.Requests != budget.Requests ||
            actual.LiveRequests != budget.LiveRequests || proof is null || !await proof.VerifyAsync(current.Family.ApplicationId, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var final = await OfflineAuthority.ReadAsync(scope, ManagedConsumption.Original(context)!, context.ClientId!, null, token);
        if (final is null || final.Email != authority.Email || !final.Effective.SequenceEqual(authority.Effective, StringComparer.Ordinal) ||
            final.Family.TokenId != context.RefreshTokenPrincipal?.GetTokenId() || maximum <= scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds())
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await receipt.RequireSpentAsync(scope, token);
    }

    /// <summary>Detect missing or substituted records after save callbacks with an independent database read.</summary>
    private async ValueTask SaveAsync(OfflineSession family, CancellationToken token)
    {
        var db = scope.Owner.Database;
        db.Attach(family);
        family.ObservedAt = ManagedLoginRules.Observe(scope.Owner.Clock, family.ObservedAt);
        family.Revision = checked(family.Revision + 1);
        family.Ceiling = string.Join(' ', authority.Effective);
        family.TokenId = context.RefreshTokenPrincipal?.GetTokenId();
        var audit = new SecurityAuditIntent
        {
            Event = Renewed,
            ActorType = Account,
            ActorId = family.UserId,
            RelatedCorrelationId = family.CorrelationId,
            TargetType = Application,
            TargetId = family.ApplicationId,
            Outcome = Accepted,
            OccurredAt = family.ObservedAt
        };
        db.Add(audit);
        var expected = FactorBinding.Digest(family);
        var witness = FactorBinding.Digest(audit);
        await db.SaveChangesAsync(token);
        if (expected != FactorBinding.Digest(await db.Set<OfflineSession>().AsNoTracking().SingleAsync(row => row.SelectorDigest == family.SelectorDigest, token)) ||
            witness != FactorBinding.Digest(await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, token)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
