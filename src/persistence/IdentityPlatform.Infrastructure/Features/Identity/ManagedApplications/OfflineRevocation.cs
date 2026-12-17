using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Revokes exactly one verified native family, retaining spent entries and an independent audit for reconciliation.</summary>
internal static class OfflineRevocation
{
    internal const string ClientRevocation = "managed-offline-client-revoked";
    internal const string Withdrawal = "managed-offline-withdrawn";
    internal const string Replay = "managed-offline-replayed";
    private const string Account = "account", Application = "application", Accepted = "accepted";

    /// <summary>Require native ownership before revoking linked tokens. A failed write cannot publish a completed withdrawal.</summary>
    internal static async ValueTask EndAsync(ProtocolStorageScope scope, OfflineSession family, string reason, CancellationToken token, string? actor = null)
    {
        var id = family.AuthorizationId ?? throw ProtocolStorageOwner.Unavailable();
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var native = await manager.FindByIdAsync(id, token);
        if (native is null || !await ProtocolStorageRows.ReloadAsync(scope, native, token) ||
            await manager.GetIdAsync(native, token) != id || await manager.GetSubjectAsync(native, token) != family.UserId ||
            await manager.GetApplicationIdAsync(native, token) != family.ApplicationId ||
            !await manager.HasTypeAsync(native, OpenIddictConstants.AuthorizationTypes.AdHoc, token) ||
            !await manager.HasStatusAsync(native, OpenIddictConstants.Statuses.Revoked, token) && !await manager.TryRevokeAsync(native, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await scope.Services.GetRequiredService<IOpenIddictTokenManager>().RevokeByAuthorizationIdAsync(id, token);
        await scope.Owner.RunAsync(current => RecordAsync(scope, family, reason, current, actor), token, write: true);
        if (!await ProtocolStorageRows.ReloadAsync(scope, native, token) ||
            !await manager.HasStatusAsync(native, OpenIddictConstants.Statuses.Revoked, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Verify the complete persisted mutation independently after the last save callback.</summary>
    private static async ValueTask RecordAsync(ProtocolStorageScope scope, OfflineSession family, string reason, CancellationToken token, string? actor = null)
    {
        var db = scope.Owner.Database;
        db.Attach(family);
        family.Blocked = true;
        family.Revision = checked(family.Revision + 1);
        family.ObservedAt = ManagedLoginRules.Observe(scope.Owner.Clock, family.ObservedAt);
        var audit = new SecurityAuditIntent
        {
            Event = reason,
            ActorId = reason == ClientRevocation ? family.ApplicationId : actor ?? family.UserId,
            RelatedCorrelationId = family.CorrelationId,
            ActorType = reason == ClientRevocation ? Application : Account,
            TargetType = Application,
            TargetId = family.ApplicationId,
            Outcome = Accepted,
            OccurredAt = family.ObservedAt
        };
        db.Add(audit);
        var expected = FactorBinding.Digest(family);
        var witness = FactorBinding.Digest(audit);
        await db.SaveChangesAsync(token);
        var actual = await db.Set<OfflineSession>().AsNoTracking().SingleAsync(row => row.SelectorDigest == family.SelectorDigest, token);
        var evidence = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, token);
        if (expected != FactorBinding.Digest(actual) || witness != FactorBinding.Digest(evidence) ||
            await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Authorization != null &&
                row.Authorization.Id == family.AuthorizationId && row.Status != OpenIddictConstants.Statuses.Revoked, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
