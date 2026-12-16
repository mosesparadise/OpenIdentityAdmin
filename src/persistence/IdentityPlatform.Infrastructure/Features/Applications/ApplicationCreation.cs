using System.Security.Cryptography;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Creates a new native identity/hash and product lifecycle within the existing caller-owned transaction and authority receipt.</summary>
internal static class ApplicationCreation
{
    private const int SecretBytes = 32;

    /// <summary>Never adopts existing identities or copies source credentials; a clone starts disabled and retains its independent source verification.</summary>
    internal static async Task<ApplicationWriteState> StageAsync(ProtocolStorageScope scope, IOpenIddictApplicationManager manager,
        ApplicationMutationCommand command, ApplicationCloneSource? source, CancellationToken token)
    {
        await ApplicationMutationWriter.RequireNewIdentityAsync(manager, command.ClientId!, token);
        var now = ApplicationMutationWriter.Now(scope, command);
        var publicClient = command.Kind is ApplicationMutationKind.CreateNative or ApplicationMutationKind.CreateBrowser or ApplicationMutationKind.CreateDevice;
        var secret = publicClient || command.PublicKey is not null ? null : Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes));
        var descriptor = ManagedApplicationProfile.Create(command, secret);
        source?.Apply(descriptor);
        var application = await manager.CreateAsync(descriptor, token);
        var id = await manager.GetIdAsync(application, token) ?? throw ProtocolStorageOwner.Unavailable();
        if (!ApplicationEditorRules.IsText(id, ApplicationProjection.IdentifierLength) || id == command.ApplicationId)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await ApplicationMutationWriter.RequireMutableAsync(scope, id, command.ClientId!, token);
        var policy = new ApplicationPolicy
        {
            ApplicationId = id,
            Profile = RegistrationProfile(command.Kind),
            Enabled = source is null,
            Revision = 1,
            CredentialRevision = publicClient ? 0 : 1,
            CredentialIssuedAt = publicClient ? null : now,
            CredentialExpiresAt = command.CredentialExpiry?.ToUnixTimeSeconds(),
            ObservedAt = now
        };
        var requiresConsent = ApplicationConsentPolicy.AppliesTo(policy.Profile);
        var expected = new ApplicationWriteState(application, descriptor, policy, secret, cloneSource: source, origins: command.Origins,
            approvedKey: command.PublicKey, verifyConsent: requiresConsent);
        await scope.Owner.RunAsync(async current =>
        {
            scope.Owner.Database.Add(policy);
            if (requiresConsent)
            {
                scope.Owner.Database.Add(new ApplicationConsentPolicy { ApplicationId = id });
                scope.Owner.Database.Add(new ApplicationOfflinePolicy { ApplicationId = id });
            }
            if (command.PublicKey is { } approved)
            {
                scope.Owner.Database.Add(ApplicationKeyApproval.Create(policy, approved));
            }
            scope.Owner.Database.AddRange(command.Origins.Select((origin, slot) =>
                new ApplicationBrowserOrigin { ApplicationId = id, Origin = origin, Slot = slot }));
            await scope.Owner.Database.SaveChangesAsync(current);
        }, token, write: true);
        return expected;
    }

    /// <summary>Selects the stored managed profile that corresponds to the authenticated creation command.</summary>
    private static string RegistrationProfile(ApplicationMutationKind kind) => kind switch
    {
        ApplicationMutationKind.CreateMachine => MachineClientRules.Profile,
        ApplicationMutationKind.CreateMachineKey => ApplicationKeyApproval.MachineProfile,
        ApplicationMutationKind.CreateWebKey => ApplicationKeyApproval.WebProfile,
        ApplicationMutationKind.CreateNative => ApplicationEditorRules.NativeProfile,
        ApplicationMutationKind.CreateDevice => ApplicationEditorRules.DeviceProfile,
        ApplicationMutationKind.CreateBrowser => ApplicationEditorRules.BrowserProfile,
        _ => ApplicationEditorRules.Profile
    };
}
