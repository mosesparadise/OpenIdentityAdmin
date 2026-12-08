using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.Identity.Governance;

/// <summary>Rechecks native lifecycle bindings and every security-relevant part of the B3 profile originally validated by the API.</summary>
internal static class RolePermissionSource
{
    /// <summary>Uses fresh, untracked native projections and exact ordinal identifiers; the profile hash binds the whole admitted manifest.</summary>
    internal static async Task<string> ReadAsync(PlatformDbContext db, RolePermissionOrigin origin, long now, long expires, CancellationToken token)
    {
        var profile = await db.Set<AdministratorProtocolProfile>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == AdministratorProtocolProfile.SingletonId, token);
        if (profile is not { Enabled: true, Revision: > 0, ObservedAt: >= 0 } || profile.ObservedAt > now || profile.RedirectUri != origin.Callback)
        {
            throw new RolePermissionOriginRejected();
        }
        var credentialBinding = await NativeBindingAsync(db, origin, profile.ApplicationId, now, expires, token);
        var app = await db.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().Where(row => row.Id == profile.ApplicationId)
            .Select(row => new
            {
                row.Id,
                row.ClientId,
                row.ApplicationType,
                row.ClientType,
                row.ConsentType,
                Secret = row.ClientSecret != null,
                row.RedirectUris,
                row.PostLogoutRedirectUris,
                row.Permissions,
                row.Requirements,
                row.Settings,
                row.JsonWebKeySet,
                row.Properties
            }).SingleOrDefaultAsync(token);
        var scope = await db.Set<OpenIddictEntityFrameworkCoreScope>().AsNoTracking().Where(row => row.Id == profile.ScopeId)
            .Select(row => new { row.Id, row.Name, row.Resources, row.Properties }).SingleOrDefaultAsync(token);
        if (app is null || app.Secret || app.Id != profile.ApplicationId || app.ClientId != AdministratorProtocolIdentity.ClientId ||
            scope is null || scope.Id != profile.ScopeId || scope.Name != AdministratorProtocolIdentity.Scope)
        {
            throw new RolePermissionOriginRejected();
        }
        return FactorBinding.Digest(new
        {
            profile.Revision,
            profile.RedirectUri,
            profile.PublicKeyFingerprint,
            app,
            scope,
            credentialBinding
        });
    }

    /// <summary>Confirms the exact access token and authorization belong to the same subject and application and remain usable until the bounded deadline.</summary>
    private static async Task<string> NativeBindingAsync(PlatformDbContext db, RolePermissionOrigin origin, string app, long now, long expires, CancellationToken token)
    {
        var entry = await db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking().Where(row => row.Id == origin.TokenId)
            .Select(row => new { row.Id, App = row.Application!.Id, Authorization = row.Authorization!.Id, row.Subject, row.Status, row.Type, row.CreationDate, row.ExpirationDate, row.ConcurrencyToken }).SingleOrDefaultAsync(token);
        var authorization = await db.Set<OpenIddictEntityFrameworkCoreAuthorization>().AsNoTracking().Where(row => row.Id == origin.AuthorizationId)
            .Select(row => new { row.Id, App = row.Application!.Id, row.Subject, row.Status, row.Type, row.Scopes, row.CreationDate, row.ConcurrencyToken }).SingleOrDefaultAsync(token);
        if (entry is null || entry.Id != origin.TokenId || entry.App != app || entry.Authorization != origin.AuthorizationId || entry.Subject != origin.ActorId ||
            entry.Type != OpenIddictConstants.TokenTypeIdentifiers.AccessToken || entry.Status != OpenIddictConstants.Statuses.Valid ||
            entry.ExpirationDate is not { } expiry || expiry < DateTimeOffset.FromUnixTimeSeconds(expires).UtcDateTime || expires <= now ||
            authorization is null || authorization.Id != origin.AuthorizationId || authorization.App != app || authorization.Subject != origin.ActorId ||
            authorization.Status != OpenIddictConstants.Statuses.Valid)
        {
            throw new RolePermissionOriginRejected();
        }
        return FactorBinding.Digest(new
        {
            entry,
            authorization
        });
    }
}
