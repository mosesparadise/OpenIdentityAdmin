using System.Text.Json;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Governance;

/// <summary>Stores only a single allowlisted change after the management API has verified bearer, profile, grants and version under governance ownership.</summary>
internal static class RolePermissionIntents
{
    internal const int LifetimeSeconds = AdministratorRegistrationPolicy.TokenLifetimeSeconds;
    private const int ActorLimit = 8, GlobalLimit = 256;
    private const string GuidFormat = "N";

    /// <summary>Reuses an identical still-pending request without extending its original deadline; expired slots are reclaimed in the same transaction.</summary>
    internal static async Task<RolePermissionIntent> PrepareAsync(PlatformDbContext db, RolePermissionOrigin origin, GovernanceRequest request,
        string roleName, long now, long expires, CancellationToken token)
    {
        if (db.Database.CurrentTransaction is null || !GovernanceRequest.IsIdentifier(origin.ActorId) || !CeremonySecrets.IsIdentifier(origin.SessionId) ||
            !GovernanceRequest.IsIdentifier(origin.TokenId) || !GovernanceRequest.IsIdentifier(origin.AuthorizationId) || now <= 0 || expires <= now ||
            request.Action is not (GovernanceAction.AddGrant or GovernanceAction.RemoveGrant) || !Allowed(roleName, request.Permission))
        {
            throw new FactorUnavailableException();
        }
        var deadline = Math.Min(expires, checked(now + LifetimeSeconds));
        var binding = await RolePermissionSource.ReadAsync(db, origin, now, deadline, token);
        var command = new RolePermissionCommand(origin, request.RoleId!, roleName, request.Permission!, request.Action == GovernanceAction.AddGrant, request.Versions, binding);
        var payload = JsonSerializer.Serialize(command);
        var rows = db.Set<RolePermissionIntent>();
        await rows.Where(row => row.ExpiresAt <= now).ExecuteDeleteAsync(token);
        var own = await Observations(db).Where(row => row.ActorId == origin.ActorId).OrderBy(row => row.Handle).Take(ActorLimit + 1).ToArrayAsync(token);
        if (own.Length > ActorLimit || own.Any(row => row.ActorId != origin.ActorId) || payload.Length > RolePermissionIntent.PayloadLength)
        {
            throw new FactorUnavailableException();
        }
        if (own.SingleOrDefault(row => row.Payload == payload) is { } existing)
        {
            existing.RequireTime(now);
            return existing;
        }
        if (own.Length == ActorLimit || await rows.CountAsync(token) >= GlobalLimit)
        {
            throw new RolePermissionCapacityException();
        }
        var intent = new RolePermissionIntent { Handle = Guid.NewGuid().ToString(GuidFormat), ActorId = origin.ActorId, Payload = payload, CreatedAt = now, ExpiresAt = deadline };
        rows.Add(intent);
        await db.SaveChangesAsync(token);
        if (intent.ActorId != origin.ActorId || intent.Payload != payload || intent.CreatedAt != now || intent.ExpiresAt != deadline ||
            !intent.Matches(await Observations(db).SingleOrDefaultAsync(row => row.Handle == intent.Handle, token)))
        {
            throw new FactorUnavailableException();
        }
        return intent;
    }

    /// <summary>Returns a bounded projection even if a damaged legacy/native row exceeds SQL Server's large Unicode column bound.</summary>
    internal static IQueryable<RolePermissionIntent> Observations(PlatformDbContext db) =>
        db.Set<RolePermissionIntent>().AsNoTracking().Select(row => new RolePermissionIntent
        {
            Handle = row.Handle,
            ActorId = row.ActorId,
            CreatedAt = row.CreatedAt,
            ExpiresAt = row.ExpiresAt,
            Payload = row.Payload.Substring(0, RolePermissionIntent.PayloadLength + 1)
        });

    /// <summary>Rejects every target except an exact specialist bundle and an exact permission in its finite product catalogue.</summary>
    internal static bool Allowed(string name, string? permission) => RolePermissionRules.IsSpecialist(name) &&
        AdministratorPermissions.Bundles.TryGetValue(name, out var bundle) && permission is not null && bundle.Contains(permission);
}

/// <summary>Denotes a full bounded queue after equivalent requests and expired rows have been accounted for.</summary>
internal sealed class RolePermissionCapacityException : Exception;
