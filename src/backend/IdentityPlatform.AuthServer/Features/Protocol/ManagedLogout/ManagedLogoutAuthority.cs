using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedLogout;

/// <summary>Resolve the original browser-bound managed sign-in from a native ID token and the unique authorization index.</summary>
internal sealed class ManagedLogoutAuthority(ManagedRegistration registration, ManagedLoginInteraction row, ManagedIssuanceSource source,
    ClaimsPrincipal principal, long deadline)
{
    private const string Ended = "managed-session-ended", Account = "account", Application = "application", Accepted = "accepted";
    private ManagedHumanSnapshot? ended;
    internal long Deadline => deadline;
    internal string BrowserDigest => row.BrowserDigest;
    internal string Binding => FactorBinding.Digest(row);

    /// <summary>Require live native entries, exact audience, eligible account and original browser under the managed governance lock.</summary>
    internal static async ValueTask<ManagedLogoutAuthority?> ReadAsync(ProtocolStorageScope scope, ClaimsPrincipal? hint,
        OpenIddictRequest request, string? browser, CancellationToken token)
    {
        if (hint?.Identity is not ClaimsIdentity { IsAuthenticated: true, Actor: null } || hint.Identities.Count() != 1 ||
            ManagedNativeGrant.Scalar(hint, OpenIddictConstants.Claims.Audience) is not { } audience || audience != request.ClientId ||
            ManagedNativeGrant.Scalar(hint, OpenIddictConstants.Claims.AuthorizedParty) != audience || hint.GetAuthorizationId() is not { Length: > 0 } authorization ||
            ManagedNativeGrant.Scalar(hint, OpenIddictConstants.Claims.Subject) is not { Length: > 0 } subject)
        {
            return null;
        }
        await ManagedRegistration.LockAsync(scope, token);
        var client = await ManagedRegistration.ReadAsync(scope, audience, token);
        if (client?.PostLogoutRedirectUri is null || client.PostLogoutRedirectUri != request.PostLogoutRedirectUri)
        {
            return null;
        }
        var session = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ManagedLoginInteraction>()
            .SingleOrDefaultAsync(value => value.AuthorizationId == authorization, current), token);
        if (session is not { State: ManagedLoginState.Consumed, DeviceEntryId: null } || session.AuthorizationId != authorization ||
            session.ApplicationId != client.ApplicationId || session.ApplicationRevision != client.Revision || session.UserId != subject ||
            !ManagedLoginRules.IsSecret(session.BrowserDigest) || browser is not null && session.BrowserDigest != browser || session.ExpiresAt <= ManagedLoginRules.Observe(scope.Owner.Clock, session.ObservedAt) ||
            !ManagedScopeBinding.Read(session).Granted.Contains(OpenIddictConstants.Scopes.OpenId, StringComparer.Ordinal) ||
            !await ManagedScopePolicy.TryVerifyAsync(scope, audience, ManagedScopeBinding.Read(session), token) ||
            !await ManagedConsentGrant.CurrentAsync(scope, client, session, token) ||
            await ManagedNativeGrant.HintAsync(scope, hint, client, ManagedScopeBinding.Read(session).Granted, token) is not { } expiry ||
            await ManagedIssuanceSource.TryOpenAsync(scope, session, observe: false, token) is not { } authority)
        {
            return null;
        }
        var limit = Math.Min(Math.Min(session.ExpiresAt, client.ExpiresAt), expiry.ToUnixTimeSeconds());
        return new(client, session, authority, hint, limit);
    }

    /// <summary>Detach only this browser proof, retaining consumed code lineage, offline approval and independent logins.</summary>
    internal async ValueTask EndAsync(ProtocolStorageScope scope, CancellationToken token)
    {
        await scope.Owner.RunAsync(async current =>
        {
            row.ObservedAt = ManagedLoginRules.Observe(scope.Owner.Clock, row.ObservedAt);
            row.BrowserDigest = ManagedLoginRules.SignedOut;
            row.Revision = checked(row.Revision + 1);
            var audit = new SecurityAuditIntent
            {
                Event = Ended,
                ActorType = Account,
                ActorId = row.UserId,
                TargetType = Application,
                TargetId = registration.ApplicationId,
                Outcome = Accepted,
                OccurredAt = row.ObservedAt
            };
            ended = source.Snapshot(row, audit);
            var db = (PlatformDbContext)scope.Owner.Database;
            db.Add(audit);
            await db.SaveChangesAsync(current);
        }, token, write: true);
    }

    /// <summary>Recheck exact session, account, audit and grant state after native formatting and response callbacks.</summary>
    internal async ValueTask VerifyAsync(ProtocolStorageScope scope, CancellationToken token)
    {
        var snapshot = ended ?? throw ProtocolStorageOwner.Unavailable();
        await scope.Owner.RunAsync(current => new ValueTask(snapshot.VerifyAsync((PlatformDbContext)scope.Owner.Database,
            scope.Owner.Clock, current)), token);
        if (!await ManagedConsentGrant.CurrentAsync(scope, registration, row, token) ||
            !await ManagedScopePolicy.TryVerifyAsync(scope, registration.ClientId, ManagedScopeBinding.Read(row), token) ||
            !registration.Matches(await ManagedRegistration.ReadAsync(scope, registration.ClientId, token)) ||
            await ManagedNativeGrant.HintAsync(scope, principal, registration, ManagedScopeBinding.Read(row).Granted, token) is not { } expires ||
            expires.ToUnixTimeSeconds() < deadline || scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds() >= deadline)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
