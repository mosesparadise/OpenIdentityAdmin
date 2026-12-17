using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Revoke one managed access token while leaving the authorization and independent tokens intact.</summary>
internal static class AccessRevocation
{
    internal const string Event = "managed-access-client-revoked";
    private const string Application = "application", Accepted = "accepted";

    /// <summary>Require a durable manager transition and its non-secret client audit in the same request transaction.</summary>
    internal static async ValueTask EndAsync(ProtocolStorageScope scope, object entry, string applicationId, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        if (!await manager.TryRevokeAsync(entry, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await scope.Owner.RunAsync(async current =>
        {
            var db = scope.Owner.Database;
            var audit = new SecurityAuditIntent
            {
                Event = Event,
                ActorId = applicationId,
                ActorType = Application,
                TargetType = Application,
                TargetId = applicationId,
                Outcome = Accepted,
                OccurredAt = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds()
            };
            var expected = FactorBinding.Digest(audit);
            db.Add(audit);
            await db.SaveChangesAsync(current);
            if (expected != FactorBinding.Digest(await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, current)))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }, token, write: true);
        if (!await ProtocolStorageRows.ReloadAsync(scope, entry, token) ||
            !await manager.HasStatusAsync(entry, OpenIddictConstants.Statuses.Revoked, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
