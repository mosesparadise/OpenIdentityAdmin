using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Registration;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace IdentityPlatform.AuthServer.Features.Accounts.Shared;

/// <summary>Fails closed for disabled or unknown compiled pages instead of exposing every Razor page through MapRazorPages.</summary>
internal sealed class AccountPageConvention(bool pilot, bool administrator, bool browser = false, bool managed = false, bool recovery = false, bool registration = false, bool reset = false, bool federation = false) : IPageRouteModelConvention
{
    private const string ExternalStart = "/Federation/Start";
    private const string ExternalCallback = "/Federation/Callback";
    private const string Forgot = "/SelfService/Forgot", Change = "/SelfService/Change";
    private const string Start = "/Registration/Start", Complete = "/Registration/Complete";
    private const string ManagedPage = "/ManagedApplications/Index";
    private const string DevicePage = "/Devices/Index";
    private const string DeviceRoute = "account/device";
    private const string ManagedRoute = "account/application/sign-in";
    private static readonly Dictionary<string, string> OrdinaryPages = new(StringComparer.Ordinal)
    {
        ["/Passkeys/Manage"] = "account/passkeys",
        ["/Passkeys/SignIn"] = "account/passkey",
        ["/Authenticator/Manage"] = "account/authenticator",
        ["/Authenticator/Codes"] = "account/recovery-codes",
        ["/Authenticator/Verify"] = "account/verify",
        ["/Authenticator/Recover"] = "account/recover-authenticator",
        ["/OrdinarySession/Account"] = "account",
        ["/OrdinarySession/SignIn"] = "account/sign-in",
        ["/OrdinarySession/SignOut"] = "account/sign-out",
        ["/OrdinaryRecovery/Owner"] = "account/recovery/account",
        ["/OrdinaryRecovery/Reset"] = "account/recovery/reset",
        ["/OrdinaryRecovery/Confirm"] = "account/recovery/confirm-address"
    };
    private static readonly Dictionary<string, string> PilotPages = new(StringComparer.Ordinal)
    {
        ["/Login/Index"] = "account/login",
        ["/Login/Complete"] = "account/complete"
    };
    private static readonly Dictionary<string, string> AdministratorPages = new(StringComparer.Ordinal)
    {
        ["/Enrollment/Index"] = "account/administrator/enrollment",
        ["/AdministratorPasskeys/Manage"] = "account/administrator/security/passkeys",
        ["/AdministratorPasskeys/SignIn"] = "account/administrator/passkey",
        ["/Mfa/Login"] = "account/administrator/login",
        ["/Mfa/Index"] = "account/administrator/mfa",
        ["/Recovery/Index"] = "account/administrator/recovery",
        ["/Recovery/Verify"] = "account/administrator/recovery/verify",
        ["/Security/Replacement"] = "account/administrator/security/replacement",
        ["/Security/Replace"] = "account/administrator/security/replacement/verify",
        ["/Security/Confirm"] = "account/administrator/security/replacement/confirm",
        ["/Security/Regeneration"] = "account/administrator/security/recovery-codes",
        ["/Security/Regenerate"] = "account/administrator/security/recovery-codes/verify",
        ["/Security/Index"] = "account/administrator/security",
        ["/Security/Logout"] = "account/administrator/logout"
    };

    private static readonly Dictionary<string, string> BrowserPages = new(StringComparer.Ordinal)
    {
        ["/Browser/Login"] = "account/administrator/browser/login",
        ["/Browser/Mfa"] = "account/administrator/browser/mfa",
        ["/RolePermissions/Confirm"] = "account/administrator/roles/permissions/confirm"
    };

    /// <summary>Retains only an enabled page's exact intended route; aliases and unknown pages receive no selectors.</summary>
    public void Apply(PageRouteModel model)
    {
        var route = AllowedRoute(model.ViewEnginePath);
        for (var index = model.Selectors.Count - 1; index >= 0; index--)
        {
            var template = model.Selectors[index].AttributeRouteModel?.Template?.TrimStart('/');
            if (route is null || !string.Equals(template, route, StringComparison.Ordinal))
            {
                model.Selectors.RemoveAt(index);
            }
            else if (managed && model.ViewEnginePath is ManagedPage or DevicePage)
            {
                model.Selectors[index].EndpointMetadata.Add(new IdentityPlatform.AuthServer.Features.Accounts.ManagedApplications.ManagedAccountEndpoint());
            }
            else if (pilot && PilotPages.ContainsKey(model.ViewEnginePath))
            {
                model.Selectors[index].EndpointMetadata.Add(new PilotAccountEndpoint());
            }
        }
    }

    /// <summary>Resolves an explicitly supported page only when its feature was enabled at composition.</summary>
    private string? AllowedRoute(string page)
    {
        if (recovery && federation && page is ExternalStart or ExternalCallback)
        {
            return (page == ExternalStart ? Federation.FederationProfile.Start : Federation.FederationProfile.Callback).TrimStart('/');
        }
        if (recovery && reset && page is Forgot or Change)
        {
            return (page == Forgot ? SelfServiceResetPolicy.Start : SelfServiceResetPolicy.Finish).TrimStart('/');
        }
        if (recovery && registration && page is Start or Complete)
        {
            return (page == Start ? RegistrationProtection.Start : RegistrationProtection.Complete).TrimStart('/');
        }
        if (recovery && OrdinaryPages.TryGetValue(page, out var recoveryRoute))
        {
            return recoveryRoute;
        }
        if (administrator && managed && page == DevicePage)
        {
            return DeviceRoute;
        }
        if (administrator && managed && page == ManagedPage)
        {
            return ManagedRoute;
        }
        if (pilot && PilotPages.TryGetValue(page, out var pilotRoute))
        {
            return pilotRoute;
        }
        if (administrator && browser && BrowserPages.TryGetValue(page, out var browserRoute))
        {
            return browserRoute;
        }
        return administrator && AdministratorPages.TryGetValue(page, out var adminRoute) ? adminRoute : null;
    }
}
