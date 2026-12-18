using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Defines the managed confidential web and public native descriptors used for registration and current-profile checks.</summary>
internal static class ManagedApplicationProfile
{
    private static readonly string[] Permissions = [OpenIddictConstants.Permissions.Endpoints.Authorization,
        OpenIddictConstants.Permissions.Endpoints.Token, OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode,
        OpenIddictConstants.Permissions.ResponseTypes.Code];
    private static readonly string[] MachinePermissions = [OpenIddictConstants.Permissions.Endpoints.Token, OpenIddictConstants.Permissions.GrantTypes.ClientCredentials];
    private static readonly string[] Requirements = [OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange];
    internal static string OpenIdPermissionsDigest => FactorBinding.Digest(Permissions.Order(StringComparer.Ordinal).ToArray());

    /// <summary>Keep the endpoint and mandatory native enforcement inseparable for confidential secret web registrations.</summary>
    internal static void RequirePar(OpenIddictApplicationDescriptor descriptor)
    {
        descriptor.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.PushedAuthorization);
        descriptor.Requirements.Add(OpenIddictConstants.Requirements.Features.PushedAuthorizationRequests);
    }

    /// <summary>Read the designation only in conjunction with exact descriptor validation.</summary>
    internal static bool RequiresPar(OpenIddictApplicationDescriptor descriptor) =>
        descriptor.Requirements.Contains(OpenIddictConstants.Requirements.Features.PushedAuthorizationRequests);

    /// <summary>Builds a native descriptor from immutable validated intent without allowing arbitrary grants, scopes or settings.</summary>
    internal static OpenIddictApplicationDescriptor Create(ApplicationMutationCommand command, string? secret)
    {
        if (command.Kind == ApplicationMutationKind.CreateDevice)
        {
            return DeviceClientRegistration.Descriptor(command.ClientId!, command.DisplayName!);
        }
        var native = command.Kind == ApplicationMutationKind.CreateNative;
        var result = new OpenIddictApplicationDescriptor
        {
            ApplicationType = native ? OpenIddictConstants.ApplicationTypes.Native : OpenIddictConstants.ApplicationTypes.Web,
            ClientType = command.Kind is ApplicationMutationKind.CreateNative or ApplicationMutationKind.CreateBrowser ? OpenIddictConstants.ClientTypes.Public : OpenIddictConstants.ClientTypes.Confidential,
            ConsentType = OpenIddictConstants.ConsentTypes.Explicit,
            ClientId = command.ClientId,
            ClientSecret = secret,
            DisplayName = command.DisplayName
        };
        if (command.PublicKey is { } key)
        {
            result.JsonWebKeySet = new Microsoft.IdentityModel.Tokens.JsonWebKeySet();
            result.JsonWebKeySet.Keys.Add(key.CreateNativeKey());
        }
        if (command.Kind is ApplicationMutationKind.CreateMachine or ApplicationMutationKind.CreateMachineKey)
        {
            result.Permissions.UnionWith(MachinePermissions);
            return result;
        }
        result.Permissions.UnionWith(Permissions);
        result.Requirements.UnionWith(Requirements);
        if (command.RequirePar)
        {
            RequirePar(result);
        }
        if (command.PostLogoutRedirectUri is { } destination)
        {
            result.PostLogoutRedirectUris.Add(new Uri(destination));
            result.Permissions.Add(OpenIddictConstants.Permissions.Endpoints.EndSession);
        }
        result.RedirectUris.UnionWith(command.Redirects.Select(value => new Uri(value)));
        return result;
    }

    /// <summary>Rejects native configuration drift instead of adopting arbitrary registrations into the supported write profile.</summary>
    internal static bool Matches(OpenIddictApplicationDescriptor value) =>
        MatchesManagement(value) && value.Permissions.All(permission => Permissions.Contains(permission, StringComparer.Ordinal) ||
            permission is OpenIddictConstants.Permissions.Endpoints.PushedAuthorization or OpenIddictConstants.Permissions.Endpoints.EndSession);

    /// <summary>Allows only finite additional scope permissions for administration; this does not activate extended issuer eligibility.</summary>
    internal static bool MatchesManagement(OpenIddictApplicationDescriptor value) =>
        value.ApplicationType == OpenIddictConstants.ApplicationTypes.Web && value.ClientType == OpenIddictConstants.ClientTypes.Confidential &&
        MatchesCodeProfile(value, ApplicationEditorRules.IsRedirect);

    /// <summary>Requires an exact association between persisted profile and the native authentication and grant configuration.</summary>
    internal static bool MatchesProfile(string profile, OpenIddictApplicationDescriptor value) => profile switch
    {
        MachineClientRules.Profile => MatchesMachine(value) && !string.IsNullOrEmpty(value.ClientSecret),
        ApplicationEditorRules.DeviceProfile => DeviceClientRegistration.Matches(value),
        ApplicationEditorRules.BrowserProfile => value.ApplicationType == OpenIddictConstants.ApplicationTypes.Web &&
            value.ClientType == OpenIddictConstants.ClientTypes.Public && value.ClientSecret is null && MatchesCodeProfile(value, ApplicationEditorRules.IsRedirect),
        ApplicationEditorRules.NativeProfile => MatchesNative(value),
        ApplicationEditorRules.Profile => MatchesManagement(value) && !string.IsNullOrEmpty(value.ClientSecret),
        _ => false
    };

    /// <summary>Allows exactly a confidential machine grant plus finite catalogue permissions, with no redirect or interactive capabilities.</summary>
    internal static bool MatchesMachine(OpenIddictApplicationDescriptor value, bool hasKey = false) =>
        value.ApplicationType == OpenIddictConstants.ApplicationTypes.Web && value.ClientType == OpenIddictConstants.ClientTypes.Confidential &&
        value.ConsentType == OpenIddictConstants.ConsentTypes.Explicit && ApplicationEditorRules.IsClientId(value.ClientId) &&
        ApplicationEditorRules.IsText(value.DisplayName, ApplicationProjection.DisplayNameLength) && value.RedirectUris.Count == 0 &&
        value.Permissions.IsSupersetOf(MachinePermissions) && AdditionalPermissions(value.Permissions, MachinePermissions) &&
        value.Requirements.Count == 0 && value.PostLogoutRedirectUris.Count == 0 && hasKey == (value.JsonWebKeySet is not null) &&
        value.Properties.Count == 0 && value.Settings.Count == 0 && value.DisplayNames.Count == 0;

    /// <summary>Checks the full native profile for a locally keyed confidential registration before consuming its assertion.</summary>
    internal static bool MatchesKeyProfile(string profile, OpenIddictApplicationDescriptor descriptor) =>
        descriptor.ClientSecret is null && descriptor.JsonWebKeySet is not null && profile switch
        {
            ApplicationKeyApproval.MachineProfile => MatchesMachine(descriptor, hasKey: true),
            ApplicationKeyApproval.WebProfile => descriptor.ApplicationType == OpenIddictConstants.ApplicationTypes.Web &&
                descriptor.ClientType == OpenIddictConstants.ClientTypes.Confidential && MatchesCodeProfile(descriptor, ApplicationEditorRules.IsRedirect, hasKey: true),
            _ => false
        };

    /// <summary>Requires native public S256 with an OS-associated HTTPS callback and no client credential.</summary>
    internal static bool MatchesNative(OpenIddictApplicationDescriptor value) =>
        value.ApplicationType == OpenIddictConstants.ApplicationTypes.Native && value.ClientType == OpenIddictConstants.ClientTypes.Public &&
        value.ClientSecret is null && MatchesCodeProfile(value, ApplicationEditorRules.IsNativeRedirect);

    /// <summary>Validates the exact common code grant before applying a profile-specific callback policy.</summary>
    private static bool MatchesCodeProfile(OpenIddictApplicationDescriptor value, Func<string?, bool> callback, bool hasKey = false) =>
        value.ConsentType == OpenIddictConstants.ConsentTypes.Explicit && ApplicationEditorRules.IsClientId(value.ClientId) &&
        ApplicationEditorRules.IsText(value.DisplayName, ApplicationProjection.DisplayNameLength) &&
        value.RedirectUris.Count is > 0 and <= ApplicationEditorRules.MaximumRedirects && value.RedirectUris.All(uri => callback(uri.OriginalString)) &&
        CodePermissions(value, hasKey) &&
        hasKey == (value.JsonWebKeySet is not null) && value.Properties.Count == 0 && value.Settings.Count == 0 && value.DisplayNames.Count == 0;

    /// <summary>Reject either half of the PAR pair in isolation, and reject both on every other profile.</summary>
    private static bool CodePermissions(OpenIddictApplicationDescriptor value, bool hasKey)
    {
        var confidential = value.ClientType == OpenIddictConstants.ClientTypes.Confidential;
        var pushed = RequiresPar(value);
        if (pushed && (!confidential || hasKey) || pushed != value.Permissions.Contains(OpenIddictConstants.Permissions.Endpoints.PushedAuthorization))
        {
            return false;
        }
        string[] allowed = confidential ? [.. Permissions, OpenIddictConstants.Permissions.GrantTypes.RefreshToken] : Permissions;
        if (value.Permissions.Contains(OpenIddictConstants.Permissions.Endpoints.EndSession))
        {
            if (!confidential || hasKey || value.PostLogoutRedirectUris.Count != 1 ||
                !ApplicationEditorRules.IsLogoutReturn(value.PostLogoutRedirectUris.Single().OriginalString, value.RedirectUris.Select(uri => uri.OriginalString)))
            {
                return false;
            }
            allowed = [.. allowed, OpenIddictConstants.Permissions.Endpoints.EndSession];
        }
        else if (value.PostLogoutRedirectUris.Count != 0)
        {
            return false;
        }
        return value.Permissions.IsSupersetOf(Permissions) &&
            AdditionalPermissions(value.Permissions, pushed ? [.. allowed, OpenIddictConstants.Permissions.Endpoints.PushedAuthorization] : allowed) &&
            value.Requirements.SetEquals(pushed ? [.. Requirements, OpenIddictConstants.Requirements.Features.PushedAuthorizationRequests] : Requirements);
    }

    /// <summary>Rejects extra endpoints/grants and reserved or oversized scope names without requiring disabled assignments to disappear.</summary>
    private static bool AdditionalPermissions(HashSet<string> permissions, string[] required)
    {
        var additional = permissions.Except(required, StringComparer.Ordinal).ToArray();
        var prefix = OpenIddictConstants.Permissions.Prefixes.Scope;
        return additional.All(value => value.StartsWith(prefix, StringComparison.Ordinal)) &&
            CatalogueRules.IsAssignment(additional.Select(value => value[prefix.Length..]).ToArray());
    }
}
