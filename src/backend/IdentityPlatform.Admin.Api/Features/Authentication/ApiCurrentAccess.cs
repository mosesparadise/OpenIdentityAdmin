using System.Collections.Frozen;
using System.Text.Json.Nodes;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Core.Features.Documentation;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Persistence;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Admin.Api.Features.Authentication;

/// <summary>Reads current account/session and persisted permission under rollback-only ownership; no factor keys or clock writes are used.</summary>
internal static class ApiCurrentAccess
{
    private const string ReadPermission = "applications.read";
    private const string ScopePermission = "scopes.read";
    private const string AudiencePermission = "audiences.read";

    /// <summary>Distinguishes current authentication denial from an otherwise eligible account lacking its persisted grant.</summary>
    internal static async Task<(int Status, long SourceExpiry, FrozenSet<string> Grants)> ReadAsync(IServiceProvider services, PlatformDbContext database,
        CeremonyTransaction transaction, ApiIdentity identity, string callback, TimeProvider clock, ApiReadResource resource = ApiReadResource.Applications)
    {
        var current = await PermissionsAsync(services, database, transaction, identity, callback, clock);
        if (current is null)
        {
            return (StatusCodes.Status401Unauthorized, 0, FrozenSet<string>.Empty);
        }
        var allowed = resource == ApiReadResource.RolePermissions
            ? GovernancePermissions.Required(GovernanceAction.AddGrant).IsSubsetOf(current.Grants)
            : current.Grants.Contains(Permission(resource));
        return (allowed ? StatusCodes.Status200OK : StatusCodes.Status403Forbidden, current.ExpiresAt, current.Grants);
    }

    /// <summary>Derives the complete current grant set from the same independently verified source session and native client profile as management reads.</summary>
    private static async Task<GrantObservation?> PermissionsAsync(IServiceProvider services, PlatformDbContext database,
        CeremonyTransaction transaction, ApiIdentity identity, string callback, TimeProvider clock)
    {
        transaction.RequireApiRead(database, identity.Subject);
        var state = await ApiSourceObservation.ReadAsync(database, identity, clock, transaction.Token);
        if (state is null || !await ApiReadProfile.AllowsAsync(services, database, transaction, identity, callback, clock.GetUtcNow().ToUnixTimeSeconds()))
        {
            return null;
        }
        var grants = await new GovernanceGrants(database).ReadApiAsync(transaction, identity.Subject);
        transaction.RequireApiRead(database, identity.Subject);
        return new(grants.Permissions(identity.Subject), state.ExpiresAt);
    }

    /// <summary>Projects the native contract within the live reader transaction and the earliest current token or source deadline.</summary>
    internal static async Task<ReaderDocument?> ProjectAsync(IServiceProvider services, PlatformDbContext database, CeremonyTransaction transaction,
        ApiIdentity identity, string callback, TimeProvider clock, JsonObject document)
    {
        transaction.RequireApiRead(database, identity.Subject);
        var started = clock.GetUtcNow();
        var current = await PermissionsAsync(services, database, transaction, identity, callback, clock);
        if (current is null)
        {
            return null;
        }
        var tokens = services.GetRequiredService<IOpenIddictTokenManager>();
        var entry = await tokens.FindByIdAsync(identity.TokenId, transaction.Token);
        var persisted = entry is null ? null : await tokens.GetExpirationDateAsync(entry, transaction.Token);
        if (persisted is null)
        {
            return null;
        }
        var deadline = Math.Min(current.ExpiresAt, Math.Min(identity.ExpiresAt.ToUnixTimeSeconds(), persisted.Value.ToUnixTimeSeconds()));
        if (started.ToUnixTimeSeconds() >= deadline)
        {
            return null;
        }
        var filtered = PermissionContract.Create(document, current.Grants);
        var finished = clock.GetUtcNow();
        transaction.RequireApiRead(database, identity.Subject);
        return finished >= started && finished.ToUnixTimeSeconds() < deadline ? new(filtered, deadline) : null;
    }

    /// <summary>Includes current native expiry as well as original signed and source expiry; a read never lengthens an observed lifetime.</summary>
    internal static async Task<DateTimeOffset> ExpiryAsync(IServiceProvider services, ApiIdentity identity, long sourceExpiry, TimeProvider clock, CancellationToken token)
    {
        var manager = services.GetRequiredService<IOpenIddictTokenManager>();
        var native = await manager.FindByIdAsync(identity.TokenId, token);
        var nativeExpiry = native is null ? null : await manager.GetExpirationDateAsync(native, token);
        if (nativeExpiry is null || nativeExpiry <= clock.GetUtcNow())
        {
            throw new ApplicationHttpRejected(StatusCodes.Status401Unauthorized);
        }
        return new[] { identity.ExpiresAt, nativeExpiry.Value, DateTimeOffset.FromUnixTimeSeconds(sourceExpiry) }.Min();
    }

    internal sealed record ReaderDocument(JsonObject Document, long ExpiresAt);

    private sealed record GrantObservation(FrozenSet<string> Grants, long ExpiresAt);

    /// <summary>Maps only fixed read surfaces; an unknown resource cannot fall through to another feature's grant.</summary>
    private static string Permission(ApiReadResource resource) => resource switch
    {
        ApiReadResource.Audit => AuditRules.Permission,
        ApiReadResource.ConfigurationHealth => DashboardRules.Read,
        ApiReadResource.KeyInventory => Core.Features.KeyInventory.Inventory.Permission,
        ApiReadResource.Access => AccessRoutes.GrantRead,
        ApiReadResource.Sessions => AccessRoutes.SessionRead,
        ApiReadResource.Applications => ReadPermission,
        ApiReadResource.Scopes => ScopePermission,
        ApiReadResource.Audiences => AudiencePermission,
        ApiReadResource.Roles => RoleDirectoryRules.Permission,
        ApiReadResource.Users => UserDirectoryRules.Permission,
        ApiReadResource.Recovery => RequestUserRecovery.Permission,
        ApiReadResource.Unlock => UnlockUser.Permission,
        ApiReadResource.Disablement => DisableUser.Permission,
        ApiReadResource.AccountDeletion => AccountDeletionRules.Permission,
        ApiReadResource.UserProfile => UserProfileRules.Permission,
        _ => throw new InvalidOperationException()
    };

}

/// <summary>Enumerates fixed management read authority without accepting route-selected permission strings.</summary>
internal enum ApiReadResource
{
    Access, Sessions, Applications, Scopes, Audiences, Users, UserProfile, Roles, RolePermissions, Disablement, AccountDeletion, Unlock, Recovery, Audit, ConfigurationHealth, KeyInventory
}
