using System.Collections.Immutable;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Commits an independent account decision and binds the original authority to its own fixed deadline.</summary>
internal static class OfflineApproval
{
    /// <summary>Record only a digest of the verified account generations. Never copy a password, seed or security stamp.</summary>
    internal static ValueTask SaveAsync(ProtocolStorageScope scope, ManagedLoginInteraction row, ManagedRegistration registration,
        ManagedHumanRequest request, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        if (!registration.Offline || !request.Offline || !request.ForceConsent || request.DemandDigest != row.DemandDigest || row is not
            {
                State: ManagedLoginState.Approved, ConsentAuthorizationId: null, DeviceEntryId: null,
                PasswordVerifiedAt: { } password, MfaVerifiedAt: { } mfa, UserId: { } user, ConsentVerifiedAt: { } consent
            } ||
            password > mfa || mfa > consent || consent >= row.ExpiresAt)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var database = (PlatformDbContext)scope.Owner.Database;
        var policy = ManagedScopeBinding.Read(row);
        var account = new AdministratorCurrentBinding(row.SecurityStamp!, row.AuthenticationGeneration!.Value,
            row.FactorGeneration!.Value, row.EnrollmentRevision!.Value);
        var family = new OfflineSession
        {
            SelectorDigest = row.SelectorDigest,
            ApplicationId = registration.ApplicationId,
            UserId = user,
            CorrelationId = row.CorrelationId,
            PasswordVerifiedAt = password,
            AuthenticatedAt = mfa,
            ObservedAt = row.ObservedAt,
            ExpiresAt = OfflineSession.Deadline(mfa, registration.ExpiresAt),
            Policy = ManagedScopeCodec.Encode(policy),
            Proof = ConsentAuthority.Bind(user, account).Binding,
            Ceiling = string.Join(' ', Original(policy)),
            Revision = 1
        };
        var expected = FactorBinding.Digest(family);
        database.Add(family);
        await database.SaveChangesAsync(current);
        var saved = await database.Set<OfflineSession>().AsNoTracking().SingleAsync(value => value.SelectorDigest == row.SelectorDigest, current);
        if (expected != FactorBinding.Digest(saved) || !await CurrentAsync(database, saved, registration, scope.Owner.Clock, current))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }, token, write: true);

    /// <summary>Keep original refresh scope independent of the shrinking authorization ceiling.</summary>
    internal static ImmutableArray<string> Original(ManagedScopeDecision policy) => policy.Granted.Add(OpenIddictConstants.Scopes.OfflineAccess);

    /// <summary>Recheck enrollment, account state and original registration before interpreting the stored ceiling.</summary>
    internal static async Task<bool> CurrentAsync(PlatformDbContext db, OfflineSession family, ManagedRegistration registration,
        TimeProvider clock, CancellationToken token)
    {
        var policy = Policy(family);
        return !await SubjectGrantTarget.PendingAsync(db, family.AuthorizationId, null, token) &&
            registration.Offline && registration.Consent is null && family.ApplicationId == registration.ApplicationId &&
            family.ApplicationId == policy.ApplicationId && registration.Revision == policy.ApplicationRevision && !family.Blocked &&
            family.CorrelationId != Guid.Empty && family.PasswordVerifiedAt <= family.AuthenticatedAt &&
            family.AuthenticatedAt <= family.ObservedAt && family.Revision > 0 &&
            family.ExpiresAt == OfflineSession.Deadline(family.AuthenticatedAt, registration.ExpiresAt) &&
            ManagedLoginRules.Observe(clock, Math.Max(registration.ObservedAt, family.ObservedAt)) < family.ExpiresAt &&
            await AdministratorCurrentAccount.ReadAsync(db, family.UserId, clock, token) is { } account &&
            family.Proof == ConsentAuthority.Bind(family.UserId, account).Binding;
    }

    /// <summary>Decode only canonical catalogue decisions. The caller independently verifies current catalogue authority.</summary>
    internal static ManagedScopeDecision Policy(OfflineSession family) =>
        ManagedScopeCodec.Decode(family.Policy, ManagedLoginRules.Digest(family.Policy));

    /// <summary>Bind a deliberate approval to its exact consumed request before code issuance.</summary>
    internal static ValueTask<OfflineSession?> ReadAsync(ProtocolStorageScope scope, ManagedLoginInteraction row, ManagedRegistration registration,
        CancellationToken token) => scope.Owner.RunAsync<OfflineSession?>(async current =>
    {
        var database = (PlatformDbContext)scope.Owner.Database;
        var family = await database.Set<OfflineSession>().AsNoTracking().SingleOrDefaultAsync(value => value.SelectorDigest == row.SelectorDigest, current);
        if (family is not null && (family.SelectorDigest != row.SelectorDigest || family.UserId != row.UserId ||
            family.PasswordVerifiedAt != row.PasswordVerifiedAt || family.CorrelationId != row.CorrelationId ||
            family.AuthenticatedAt != row.MfaVerifiedAt || family.Policy != row.PolicySnapshot || family.AuthorizationId != row.AuthorizationId ||
            !await CurrentAsync(database, family, registration, scope.Owner.Clock, current)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return family;
    }, token);
}
