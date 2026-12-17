using System.Collections.Immutable;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Shares fresh managed registration validation while keeping extended management policy distinct from public issuer eligibility.</summary>
internal sealed record ManagedRegistrationState(ManagedRegistration Registration, ImmutableArray<string> Permissions, bool IsOpenId)
{
    /// <summary>Checks current product and native browser authority and obtains the independent ordered origin set under the governance lock.</summary>
    private static async ValueTask<ManagedRegistrationState?> ReadBrowserAsync(ProtocolStorageScope scope, IOpenIddictApplicationManager manager,
        object application, ApplicationPolicy policy, string id, string clientId, CancellationToken token)
    {
        if (policy.ApplicationId != id || policy.Retired || !policy.Enabled || policy.Revision <= 0 || policy.ObservedAt < 0 ||
            policy.CredentialRevision != 0 || policy.CredentialIssuedAt is not null || policy.CredentialExpiresAt is not null)
        {
            return null;
        }
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        if (descriptor.ClientId != clientId || !ManagedApplicationProfile.MatchesProfile(ApplicationEditorRules.BrowserProfile, descriptor))
        {
            return null;
        }
        var origins = await ApplicationBrowserOrigin.ReadAsync(scope, id, token);
        if (!BrowserOriginPolicy.IsValid(origins))
        {
            return null;
        }
        var registration = new ManagedRegistration(id, clientId, policy.Revision, 0, null, policy.ObservedAt,
            descriptor.RedirectUris.Select(uri => uri.OriginalString).Order(StringComparer.Ordinal).ToArray(), policy.Profile)
        {
            Origins = origins.ToImmutableArray()
        };
        var permissions = descriptor.Permissions.Order(StringComparer.Ordinal).ToImmutableArray();
        return new(registration, permissions, !permissions.Any(value => value.StartsWith(OpenIddictConstants.Permissions.Prefixes.Scope, StringComparison.Ordinal)));
    }

    /// <summary>Rejects missing, aliased, system-bound, expired or drifted registrations without auto-adopting native applications.</summary>
    internal static async ValueTask<ManagedRegistrationState?> ReadAsync(ProtocolStorageScope scope, string clientId, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        var application = await manager.FindByClientIdAsync(clientId, token);
        if (application is null || !await ProtocolStorageRows.ReloadAsync(scope, application, token) ||
            await manager.GetClientIdAsync(application, token) != clientId)
        {
            return null;
        }
        var id = await manager.GetIdAsync(application, token);
        if (!ApplicationEditorRules.IsText(id, ApplicationProjection.IdentifierLength))
        {
            return null;
        }
        try
        {
            await ApplicationMutationWriter.RequireMutableAsync(scope, id!, clientId, token);
        }
        catch (ApplicationMutationRejected) { return null; }
        var policy = await scope.Owner.RunAsync(current => new ValueTask<ApplicationPolicy?>(scope.Owner.Database.Set<ApplicationPolicy>()
            .AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, current)), token);
        if (policy?.Profile == ApplicationEditorRules.BrowserProfile)
        {
            return await ReadBrowserAsync(scope, manager, application, policy, id!, clientId, token);
        }
        if (policy?.Profile == ApplicationEditorRules.NativeProfile)
        {
            return await ReadNativeAsync(manager, application, policy, id!, clientId, token);
        }
        if (!ApplicationConsentPolicy.AppliesTo(policy?.Profile))
        {
            return null;
        }
        var state = policy!.Profile == ApplicationKeyApproval.WebProfile
            ? await ReadKeyedWebAsync(scope, manager, application, policy, id!, clientId, token)
            : await ReadSecretWebAsync(scope, manager, application, policy, id!, clientId, token);
        return state is null ? null : await ConsentAuthority.AttachAsync(scope, policy, state, token);
    }

    /// <summary>Accept only current, confidential secret registrations with the original managed descriptor.</summary>
    private static async ValueTask<ManagedRegistrationState?> ReadSecretWebAsync(ProtocolStorageScope scope, IOpenIddictApplicationManager manager,
        object application, ApplicationPolicy policy, string id, string clientId, CancellationToken token)
    {
        if (policy.Retired || !policy.Enabled || policy.ApplicationId != id || policy.Profile != ApplicationEditorRules.Profile ||
            policy.Revision <= 0 || policy.CredentialRevision <= 0 || policy.CredentialIssuedAt is not { } issuedAt || issuedAt > policy.ObservedAt ||
            policy.CredentialExpiresAt is not { } expiresAt || expiresAt <= ManagedLoginRules.Observe(scope.Owner.Clock, policy.ObservedAt))
        {
            return null;
        }
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        return descriptor.ClientId == clientId && ManagedApplicationProfile.MatchesManagement(descriptor) && !string.IsNullOrEmpty(descriptor.ClientSecret)
            ? new(new(id!, clientId, policy.Revision, policy.CredentialRevision, expiresAt, policy.ObservedAt,
                descriptor.RedirectUris.Select(uri => uri.OriginalString).Order(StringComparer.Ordinal).ToArray())
            {
                PostLogoutRedirectUri = descriptor.PostLogoutRedirectUris.SingleOrDefault()?.OriginalString,
                RequirePar = ManagedApplicationProfile.RequiresPar(descriptor)
            },
                descriptor.Permissions.Order(StringComparer.Ordinal).ToImmutableArray(), ManagedApplicationProfile.Matches(descriptor)) : null;
    }

    /// <summary>Reads a public registration only when both the current policy and the native descriptor identify the same secretless profile.</summary>
    private static async ValueTask<ManagedRegistrationState?> ReadNativeAsync(IOpenIddictApplicationManager manager, object application,
        ApplicationPolicy policy, string id, string clientId, CancellationToken token)
    {
        if (policy.ApplicationId != id || policy.Retired || !policy.Enabled || policy.Revision <= 0 || policy.ObservedAt < 0 ||
            policy.CredentialRevision != 0 || policy.CredentialIssuedAt is not null || policy.CredentialExpiresAt is not null)
        {
            return null;
        }
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        if (descriptor.ClientId != clientId || !ManagedApplicationProfile.MatchesNative(descriptor))
        {
            return null;
        }
        var redirects = descriptor.RedirectUris.Select(uri => uri.OriginalString).Order(StringComparer.Ordinal).ToArray();
        var permissions = descriptor.Permissions.Order(StringComparer.Ordinal).ToImmutableArray();
        return new(new(id, clientId, policy.Revision, 0, null, policy.ObservedAt, redirects, policy.Profile), permissions,
            !permissions.Any(value => value.StartsWith(OpenIddictConstants.Permissions.Prefixes.Scope, StringComparison.Ordinal)));
    }

    /// <summary>Persists a nondecreasing shared authority watermark under governance without advancing the public aggregate version.</summary>
    internal static async ValueTask<ManagedRegistration> ObserveAsync(ProtocolStorageScope scope, ManagedRegistration original, CancellationToken token)
    {
        var now = ManagedLoginRules.Observe(scope.Owner.Clock, original.ObservedAt);
        var changed = await scope.Owner.RunAsync(current => new ValueTask<int>(scope.Owner.Database.Set<ApplicationPolicy>()
            .Where(row => row.ApplicationId == original.ApplicationId && !row.Retired && row.Enabled && row.Revision == original.Revision && row.CredentialRevision == original.CredentialRevision &&
                row.ObservedAt == original.ObservedAt && row.Profile == original.Profile && row.CredentialExpiresAt == original.CredentialExpiresAt)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.ObservedAt, now), current)), token, write: true);
        var actual = original.Profile == DevicePollingWindow.Profile ? (await DeviceClientRegistration.ReadLockedAsync(scope, original.ClientId, token))?.State.Registration :
            await ManagedRegistration.ReadAsync(scope, original.ClientId, token);
        if (changed != 1 || !original.Matches(actual) || actual!.ObservedAt != now)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return actual;
    }


    /// <summary>Reads a confidential code client only while its locally registered native key and current credential approval agree.</summary>
    private static async ValueTask<ManagedRegistrationState?> ReadKeyedWebAsync(ProtocolStorageScope scope, IOpenIddictApplicationManager manager,
        object application, ApplicationPolicy policy, string id, string clientId, CancellationToken token)
    {
        if (policy.ApplicationId != id || !policy.Enabled || policy.Retired || policy.CredentialRevision <= 0 ||
            policy.Revision < policy.CredentialRevision || policy.CredentialIssuedAt is not { } issued || issued < 0 ||
            issued > policy.ObservedAt || policy.CredentialExpiresAt is not { } expires)
        {
            return null;
        }
        var descriptor = new OpenIddictApplicationDescriptor();
        await manager.PopulateAsync(descriptor, application, token);
        if (descriptor.ClientId != clientId || !ManagedApplicationProfile.MatchesKeyProfile(policy.Profile, descriptor) ||
            AdministratorPublicKey.FromNative(descriptor.JsonWebKeySet) is not { } key)
        {
            return null;
        }
        var approval = await scope.Owner.RunAsync(current => new ValueTask<ApplicationKeyApproval?>(scope.Owner.Database.Set<ApplicationKeyApproval>()
            .AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, current)), token);
        if (approval?.Matches(policy, key, key.KeyId, ApplicationKeyApproval.Material(key), ManagedLoginRules.Observe(scope.Owner.Clock, policy.ObservedAt)) != true)
        {
            return null;
        }
        var registration = new ManagedRegistration(id, clientId, policy.Revision, policy.CredentialRevision, expires, policy.ObservedAt,
            descriptor.RedirectUris.Select(uri => uri.OriginalString).Order(StringComparer.Ordinal).ToArray(), policy.Profile)
        {
            KeyFingerprint = key.Fingerprint
        };
        var permissions = descriptor.Permissions.Order(StringComparer.Ordinal).ToImmutableArray();
        return new(registration, permissions, !permissions.Any(value => value.StartsWith(OpenIddictConstants.Permissions.Prefixes.Scope, StringComparison.Ordinal)));
    }
}
