using System.Collections.Immutable;
using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.AuthServer.Features.Protocol.UserInfo;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.AuthServer.Features.Protocol.Introspection;

/// <summary>Limit online disclosure to one exact audience, its API scopes and the current identity and lifetime.</summary>
internal sealed record AccessProjection(string Subject, string Presenter, string Resource, string Scope, DateTimeOffset Expiration, UserInfoAuthority? Human)
{
    /// <summary>Run only after native signature, issuer, client and token validation. A presenter is never a substitute for an audience.</summary>
    internal static async ValueTask<AccessProjection?> ReadAsync(ProtocolStorageScope scope, IntrospectionClient caller, ClaimsPrincipal principal, CancellationToken token)
    {
        if (!principal.HasTokenType(TokenTypeIdentifiers.AccessToken) || principal.GetAudiences() is not [var resource] || caller.Resource != resource ||
            principal.GetPresenters() is not [var client] || !ManagedDemand.Candidate(client) || principal.GetClaim(Claims.ClientId) != client ||
            principal.GetClaim(Claims.Subject) is not { Length: > 0 } subject || principal.GetTokenId() is not { Length: > 0 } identifier)
        {
            return null;
        }
        try
        {
            var names = principal.GetScopes().Where(name => name is not (Scopes.OpenId or Scopes.OfflineAccess)).ToImmutableArray();
            var selection = await ApplicationScopeSelection.ReadAsync(scope, names, token);
            var scopes = selection.ForResource(caller);
            if (scopes.Length == 0)
            {
                return null;
            }
            var machine = MachineClientRules.IsMachineSubject(subject);
            var human = machine ? null : await UserInfoAuthority.ReadAsync(scope, principal, token, requireOpenId: false);
            var expiry = machine ? await MachineAsync(scope, principal, client, selection, token) : human?.Expires;
            var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
            if (expiry is null || expiry <= scope.Owner.Clock.GetUtcNow() || await manager.FindByIdAsync(identifier, token) is not { } entry ||
                !await manager.HasStatusAsync(entry, Statuses.Valid, token))
            {
                return null;
            }
            return new(subject, client, resource, string.Join(' ', scopes), expiry.Value, human);
        }
        catch (ApplicationMutationRejected) { return null; }
    }

    /// <summary>Verify the original locked human snapshot without reacquiring account locks and advancing their revisions.</summary>
    internal async ValueTask<bool> VerifyAsync(ProtocolStorageScope scope, IntrospectionClient caller, ClaimsPrincipal principal, CancellationToken token) =>
        Human is not null ? Human.Subject == Subject && Human.Registration.ClientId == Presenter &&
            await Human.VerifyAsync(scope, principal, token) : this == await ReadAsync(scope, caller, principal, token);

    /// <summary>Require the live machine assignment, original catalogue identifiers and an active native entry from this exact service.</summary>
    private static async ValueTask<DateTimeOffset?> MachineAsync(ProtocolStorageScope scope, ClaimsPrincipal principal, string client,
        ApplicationScopeSelection selection, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await manager.FindByClientIdAsync(client, token);
        if (application is null || !await ProtocolStorageRows.ReloadAsync(scope, application, token) ||
            await manager.GetIdAsync(application, token) is not { } id || principal.GetAuthorizationId() is not null ||
            principal.GetClaim(Claims.Subject) != MachineClientRules.Subject(id) || principal.GetClaim(MachineClientRules.IdentityType) != MachineClientRules.Machine ||
            !selection.MachineResources().SequenceEqual(principal.GetAudiences(), StringComparer.Ordinal))
        {
            return null;
        }
        var policy = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ApplicationPolicy>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.ApplicationId == id, current), token);
        if (policy is null || !MachineGrant.Eligible(policy, id, scope.Owner.Clock))
        {
            return null;
        }
        await ApplicationMutationWriter.RequireMutableAsync(scope, id, client, token);
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        if (descriptor.ClientId != client || !await CurrentAsync(scope, policy, descriptor, token) ||
            principal.GetScopes().Any(name => !descriptor.Permissions.Contains(Permissions.Prefixes.Scope + name)) ||
            !await selection.MachineReferences(policy.Revision).MatchesAsync(scope, principal.GetTokenId()!, token) ||
            await AdministratorNativeToken.ExpirationAsync(scope, principal, TokenTypeIdentifiers.AccessToken, id, token) is not { } expiry)
        {
            return null;
        }
        var credential = DateTimeOffset.FromUnixTimeSeconds(policy.CredentialExpiresAt!.Value);
        return UserInfoLifetime.Bound(principal, expiry < credential ? expiry : credential, scope.Owner.Clock.GetUtcNow());
    }

    /// <summary>Require the exact native application profile and current key approval for signed machine clients.</summary>
    private static async ValueTask<bool> CurrentAsync(ProtocolStorageScope scope, ApplicationPolicy policy, OpenIddictApplicationDescriptor descriptor, CancellationToken token)
    {
        return policy.Profile == MachineClientRules.Profile ? ManagedApplicationProfile.MatchesProfile(policy.Profile, descriptor) :
            ManagedApplicationProfile.MatchesKeyProfile(policy.Profile, descriptor) && AdministratorPublicKey.FromNative(descriptor.JsonWebKeySet) is { } key &&
            await MachineGrant.ApprovedKeyAsync(scope, policy, key, token);
    }
}
