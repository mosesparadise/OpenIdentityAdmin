using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Manages permanent approval separately from each code's native replay and revocation family.</summary>
internal static class ManagedConsentGrant
{
    private const string Policy = "managed_consent_v1";

    /// <summary>Resolves the exact remembered scope decision under governance and account locks. Only an explicit Remember may create one.</summary>
    internal static async ValueTask<string?> SelectAsync(ProtocolStorageScope scope, ManagedLoginInteraction row,
        ManagedHumanAction action, ManagedHumanRequest request, CancellationToken token)
    {
        if (action != ManagedHumanAction.Remember && (action != ManagedHumanAction.Mfa || request.ForceConsent || row.DeviceEntryId is not null))
        {
            return null;
        }
        if (row.DeviceEntryId is not null || row.UserId is null || row.ConsentAuthorizationId is not null ||
            row.State != (action == ManagedHumanAction.Remember ? ManagedLoginState.PendingConsent : ManagedLoginState.PendingMfa))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        if (!Fresh(scope, request, action, row))
        {
            return null;
        }
        var decision = ManagedScopeBinding.Read(row);
        var candidates = new List<object>();
        await foreach (var entry in manager.FindAsync(row.UserId, row.ApplicationId, OpenIddictConstants.Statuses.Valid,
            OpenIddictConstants.AuthorizationTypes.Permanent, decision.Granted, token))
        {
            if (candidates.Count >= ManagedLoginRules.AuthorizationLimit)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            candidates.Add(entry);
        }
        foreach (var entry in candidates)
        {
            var properties = await manager.GetPropertiesAsync(entry, token);
            if (properties.TryGetValue(Policy, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == Binding(row) &&
                await MatchesAsync(scope, manager, entry, row, token))
            {
                return await manager.GetIdAsync(entry, token) ?? throw ProtocolStorageOwner.Unavailable();
            }
        }
        return action == ManagedHumanAction.Remember ? await CreateAsync(scope, manager, row, token) : null;
    }

    /// <summary>Stale proof cannot create or reuse approval. The native handler returns login_required on resume.</summary>
    private static bool Fresh(ProtocolStorageScope scope, ManagedHumanRequest request, ManagedHumanAction action, ManagedLoginInteraction row)
    {
        if (request.MaximumAge is > 0 && row.PasswordVerifiedAt is { } proof && request.MaximumAge < row.ExpiresAt - proof)
        {
            var deadline = proof + request.MaximumAge.Value + 1;
            if (ManagedLoginRules.Observe(scope.Owner.Clock, row.ObservedAt) >= deadline)
            {
                return false;
            }
            if (action == ManagedHumanAction.Remember)
            {
                ProtocolStorageAmbient.Current!.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(deadline));
            }
        }
        return true;
    }

    /// <summary>Reserves capacity for both the permanent decision and the following ad hoc authorization.</summary>
    private static async ValueTask<string> CreateAsync(ProtocolStorageScope scope, IOpenIddictAuthorizationManager manager,
        ManagedLoginInteraction row, CancellationToken token)
    {
        var before = await ManagedNativeBudget.ReadAsync(scope, row.ObservedAt, token);
        if (before.Authorizations + 1 >= ManagedLoginRules.AuthorizationLimit)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var descriptor = new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = row.ApplicationId,
            Subject = row.UserId,
            CreationDate = scope.Owner.Clock.GetUtcNow(),
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent
        };
        descriptor.Scopes.UnionWith(ManagedScopeBinding.Read(row).Granted);
        descriptor.Properties.Add(Policy, JsonSerializer.SerializeToElement(Binding(row)));
        var grant = await manager.CreateAsync(descriptor, token);
        var after = await ManagedNativeBudget.ReadAsync(scope, row.ObservedAt, token);
        if (after != (before with
        {
            Authorizations = before.Authorizations + 1
        }) || !await MatchesAsync(scope, manager, grant, row, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return await manager.GetIdAsync(grant, token) ?? throw ProtocolStorageOwner.Unavailable();
    }

    /// <summary>Checks the exact retained authorization after callbacks and before using an existing grant at any protocol boundary.</summary>
    internal static async ValueTask<bool> CurrentAsync(ProtocolStorageScope scope, ManagedRegistration registration,
        ManagedLoginInteraction row, CancellationToken token)
    {
        if (await scope.Owner.RunAsync(async current => await SubjectGrantTarget.PendingAsync(scope.Owner.Database,
            row.AuthorizationId, row.ConsentAuthorizationId, current), token))
        {
            return false;
        }
        if (registration.Consent is { } authority)
        {
            if (row.ConsentAuthorizationId is not null || row.DeviceEntryId is not null)
            {
                return false;
            }
            return row.State is ManagedLoginState.PendingPassword or ManagedLoginState.PendingMfa or ManagedLoginState.Denied ||
                await scope.Owner.RunAsync(async current => await authority.AllowsAsync(scope.Owner.Database, row, current), token);
        }
        if (row.ConsentAuthorizationId is not { } id)
        {
            return true;
        }
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        return row.DeviceEntryId is null && row.State is ManagedLoginState.Approved or ManagedLoginState.Consumed &&
            await manager.FindByIdAsync(id, token) is { } grant && await MatchesAsync(scope, manager, grant, row, token) &&
            await manager.GetIdAsync(grant, token) == id;
    }

    /// <summary>Native search permits supersets. Accept only exact scope, subject, application, policy and authentication generation.</summary>
    private static async ValueTask<bool> MatchesAsync(ProtocolStorageScope scope, IOpenIddictAuthorizationManager manager,
        object grant, ManagedLoginInteraction row, CancellationToken token)
    {
        if (!await ProtocolStorageRows.ReloadAsync(scope, grant, token))
        {
            return false;
        }
        var id = await manager.GetIdAsync(grant, token);
        if (id is null || await scope.Owner.RunAsync(async current =>
            await SubjectGrantTarget.PendingAsync(scope.Owner.Database, id, null, current), token))
        {
            return false;
        }
        var descriptor = new OpenIddictAuthorizationDescriptor();
        await manager.PopulateAsync(descriptor, grant, token);
        return descriptor.Subject == row.UserId && descriptor.ApplicationId == row.ApplicationId &&
            descriptor.Status == OpenIddictConstants.Statuses.Valid && descriptor.Type == OpenIddictConstants.AuthorizationTypes.Permanent &&
            descriptor.CreationDate is not null && descriptor.Scopes.SetEquals(ManagedScopeBinding.Read(row).Granted) &&
            descriptor.Properties.TryGetValue(Policy, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() == Binding(row);
    }

    /// <summary>Includes assigned permissions, catalogue revisions, audience and disclosure so a scope name alone cannot carry approval forward.</summary>
    private static string Binding(ManagedLoginInteraction row) => FactorBinding.Digest(new
    {
        Decision = ManagedScopeCodec.Encode(ManagedScopeBinding.Read(row)),
        row.UserId,
        row.AuthenticationGeneration,
        row.FactorGeneration,
        row.SecurityStamp
    });
}
