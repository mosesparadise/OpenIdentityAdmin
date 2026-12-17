using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Microsoft.AspNetCore;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Completes one authenticated, durable consumption before opening any successor transaction.</summary>
internal sealed class OfflineRedemption
{
    private readonly OpenIddictServerEvents.ValidateTokenRequestContext validation;
    private readonly string predecessor;
    private readonly string family;
    private readonly string parameters;
    private readonly string proof;

    /// <summary>Capture only a successful consumption and its exact authentication and parameter bindings.</summary>
    private OfflineRedemption(OpenIddictServerEvents.ValidateTokenRequestContext context, OfflineSession session)
    {
        validation = context;
        predecessor = context.RefreshTokenPrincipal!.GetTokenId()!;
        family = FactorBinding.Digest(session);
        parameters = ManagedConsumption.Parameters(context.Request);
        proof = ManagedConsumption.Claims(context.RefreshTokenPrincipal!);
    }

    /// <summary>Keep the real validation event for this one request. No native status effect may precede client authentication.</summary>
    internal static void Defer(OpenIddictServerEvents.ValidateTokenContext context)
    {
        if (context.EndpointType != OpenIddictServerEndpointType.Token || context.Principal?.GetPresenters() is not [var client] ||
            client != context.Transaction.Request?.ClientId || !ManagedDemand.Candidate(client) ||
            context.Transaction.GetProperty<OpenIddictServerEvents.ValidateTokenContext>(typeof(OfflineRedemption).FullName!) is not null)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidToken);
            return;
        }
        context.Transaction.SetProperty(typeof(OfflineRedemption).FullName!, context);
    }

    /// <summary>Check authenticated native input under governance. Commit the family block before any fallible replay cleanup.</summary>
    internal static async ValueTask<OfflineRedemption?> ConsumeAsync(OpenIddictServerEvents.ValidateTokenRequestContext context)
    {
        var deferred = context.Transaction.GetProperty<OpenIddictServerEvents.ValidateTokenContext>(typeof(OfflineRedemption).FullName!);
        if (deferred is null || context.RefreshTokenPrincipal is not { } principal || !ReferenceEquals(principal, deferred.Principal) ||
            deferred.TokenId != principal.GetTokenId() || deferred.AuthorizationId != principal.GetAuthorizationId() ||
            context.Options.RefreshTokenReuseLeeway is not null || !context.Options.DisableSlidingRefreshTokenExpiration)
        {
            return null;
        }
        var factory = context.Transaction.GetHttpRequest()!.HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var outcome = await ProtocolStorageChild.RunAsync(factory, async (scope, token) =>
        {
            await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
            NativeErrorOrigin.RecordPhase(context.Transaction, scope.Owner);
            var session = await OwnerAsync(scope, context, principal, token);
            if (session is null)
            {
                return new Outcome(null, null);
            }
            var result = await RedeemAsync(scope, context, deferred, session, token);
            await transaction.CommitAsync(token);
            return result;
        });
        if (outcome.Replay is { } replay)
        {
            await FinishReplayAsync(factory, context.Transaction, replay);
        }
        return outcome.Receipt;
    }

    /// <summary>Verify the exact authenticated owner and original scope before replay effects, even during temporary account lockout.</summary>
    private static async ValueTask<OfflineSession?> OwnerAsync(ProtocolStorageScope scope, OpenIddictServerEvents.ValidateTokenRequestContext context,
        ClaimsPrincipal principal, CancellationToken token)
    {
        await ManagedRegistration.LockAsync(scope, token);
        if (principal.GetAuthorizationId() is not { } authorization || principal.GetPresenters() is not [var client] || client != context.ClientId ||
            await ManagedRegistration.ReadAsync(scope, client, token) is not { Offline: true } registration ||
            !NativeTokenTransport.MatchesRegistration(context.Transaction, registration) ||
            await AdministratorNativeToken.ExpirationAsync(scope, principal, OpenIddictConstants.TokenTypeIdentifiers.RefreshToken,
                registration.ApplicationId, token) is not { } deadline)
        {
            return null;
        }
        var session = await FamilyAsync(scope, principal, registration, authorization, deadline, token);
        if (session is null)
        {
            return null;
        }
        var original = OfflineApproval.Original(OfflineApproval.Policy(session));
        var names = context.Request.Scope?.Split(' ');
        return (names is null ||
            names.Length == names.Distinct(StringComparer.Ordinal).Count() && !names.Except(original, StringComparer.Ordinal).Any()) ? session : null;
    }

    /// <summary>Bind a protected refresh token to the exact original approval before redemption or voluntary revocation.</summary>
    internal static async ValueTask<OfflineSession?> FamilyAsync(ProtocolStorageScope scope, ClaimsPrincipal principal,
        ManagedRegistration registration, string authorization, DateTimeOffset deadline, CancellationToken token)
    {
        var session = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<OfflineSession>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.AuthorizationId == authorization, current), token);
        if (session is null || session.Blocked || session.AuthorizationId != authorization || session.ApplicationId != registration.ApplicationId ||
            session.UserId != principal.GetClaim(OpenIddictConstants.Claims.Subject) || session.ExpiresAt != deadline.ToUnixTimeSeconds() ||
            principal.GetClaim(ManagedDemand.SelectorClaim) is not { } selector || ManagedLoginRules.Digest(selector) != session.SelectorDigest ||
            principal.GetClaim(ManagedDemand.PolicyClaim) != ManagedLoginRules.Digest(session.Policy))
        {
            return null;
        }
        var original = OfflineApproval.Original(OfflineApproval.Policy(session));
        return principal.GetScopes().SequenceEqual(original, StringComparer.Ordinal) ? session : null;
    }

    /// <summary>Require the current token and native validation. Reject a manager concurrency failure even if native processing could continue.</summary>
    private static async ValueTask<Outcome> RedeemAsync(ProtocolStorageScope scope, OpenIddictServerEvents.ValidateTokenRequestContext context,
        OpenIddictServerEvents.ValidateTokenContext deferred, OfflineSession session, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var entry = await manager.FindByIdAsync(deferred.TokenId!, token);
        if (entry is null || !await ProtocolStorageRows.ReloadAsync(scope, entry, token))
        {
            return new(null, null);
        }
        if (await manager.HasStatusAsync(entry, OpenIddictConstants.Statuses.Redeemed, token))
        {
            await BlockAsync(scope, session, token);
            return new(null, session);
        }
        if (session.TokenId != deferred.TokenId || !await manager.HasStatusAsync(entry, OpenIddictConstants.Statuses.Valid, token) ||
            await OfflineAuthority.ReadAsync(scope, deferred.Principal!, context.ClientId!, context.Request.Scope, token) is null)
        {
            return new(null, null);
        }
        await scope.Services.GetRequiredService<OpenIddictServerHandlers.Protection.ValidateTokenEntry>().HandleAsync(deferred);
        if (deferred.IsRejected || !await manager.TryRedeemAsync(entry, token) ||
            !await ProtocolStorageRows.ReloadAsync(scope, entry, token) ||
            !await manager.HasStatusAsync(entry, OpenIddictConstants.Statuses.Redeemed, token))
        {
            return new(null, null);
        }
        return new(new OfflineRedemption(context, session), null);
    }

    /// <summary>Serialize a durable replay barrier with any competing issuance and verify it before commit.</summary>
    private static ValueTask BlockAsync(ProtocolStorageScope scope, OfflineSession family, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var db = scope.Owner.Database;
            db.Attach(family);
            family.Blocked = true;
            family.Revision = checked(family.Revision + 1);
            var digest = FactorBinding.Digest(family);
            await db.SaveChangesAsync(current);
            if (digest != FactorBinding.Digest(await db.Set<OfflineSession>().AsNoTracking()
                .SingleAsync(row => row.SelectorDigest == family.SelectorDigest, current)))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }, token, write: true);

    /// <summary>Leave the durable block in place on uncertainty. Only acknowledge replay after the native family and audit commit.</summary>
    private static async Task FinishReplayAsync(IServiceScopeFactory factory, OpenIddictServerTransaction source, OfflineSession family)
    {
        await ProtocolStorageChild.RunAsync(factory, async (scope, token) =>
        {
            await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
            NativeErrorOrigin.RecordPhase(source, scope.Owner);
            await ManagedRegistration.LockAsync(scope, token);
            await OfflineRevocation.EndAsync(scope, family, OfflineRevocation.Replay, token);
            await transaction.CommitAsync(token);
            return true;
        });
    }

    /// <summary>Use the original server principal and exact native owner on this one authenticated transaction only.</summary>
    internal bool Matches(ClaimsPrincipal principal) => principal.GetTokenId() == predecessor &&
        ManagedConsumption.Claims(principal) == proof && ManagedConsumption.Parameters(validation.Request) == parameters;

    /// <summary>Verify native redemption handoff without redeeming twice.</summary>
    internal void Require(OpenIddictServerEvents.ProcessSignInContext context)
    {
        if (!ReferenceEquals(context.Transaction, validation.Transaction) || !ReferenceEquals(validation.Request, context.Request) ||
            ManagedConsumption.Original(context) is not { } principal || !Matches(principal))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Reload the consumed predecessor in the successor epoch after reacquiring governance and account locks.</summary>
    internal async ValueTask<OfflineAuthority> OpenAsync(ProtocolStorageScope scope, OpenIddictServerEvents.ProcessSignInContext context, CancellationToken token)
    {
        Require(context);
        var principal = ManagedConsumption.Original(context)!;
        var value = await OfflineAuthority.ReadAsync(scope, principal, context.ClientId!, context.Request.Scope, token);
        if (value is null || family != FactorBinding.Digest(value.Family) || !NativeTokenTransport.MatchesRegistration(context.Transaction, value.Registration))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await RequireSpentAsync(scope, token);
        return value;
    }

    /// <summary>Never publish if the predecessor is no longer durably redeemed.</summary>
    internal async ValueTask RequireSpentAsync(ProtocolStorageScope scope, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var entry = await manager.FindByIdAsync(predecessor, token);
        if (entry is null || !await ProtocolStorageRows.ReloadAsync(scope, entry, token) ||
            !await manager.HasStatusAsync(entry, OpenIddictConstants.Statuses.Redeemed, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    private sealed record Outcome(OfflineRedemption? Receipt, OfflineSession? Replay);
}
