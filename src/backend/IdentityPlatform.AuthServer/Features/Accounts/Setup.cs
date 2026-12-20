using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.Enrollment;
using IdentityPlatform.AuthServer.Features.Accounts.Login;
using IdentityPlatform.AuthServer.Features.Accounts.Maintenance;
using IdentityPlatform.AuthServer.Features.Accounts.Mfa;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinaryRecovery;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Accounts.Passkeys;
using IdentityPlatform.AuthServer.Features.Accounts.Recovery;
using IdentityPlatform.AuthServer.Features.Accounts.Security;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Pilot;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts;

/// <summary>Composes enabled account families once, independently of protocol registration.</summary>
internal static class Setup
{
    /// <summary>Registers common protections and only the requested authentication schemes and page families.</summary>
    internal static IServiceCollection AddAccounts(this IServiceCollection services, bool pilot, bool administrator, BrowserAccountProfile? browser = null, bool managed = false, bool recovery = false, RegistrationProtection? registration = null, SelfServiceResetPolicy? reset = null)
    {
        services.AddIdentityCore<PlatformUser>().AddSignInManager();
        services.Configure<IdentityOptions>(AccountOptions.Identity);
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = AccountPolicy.PasswordIterations);
        services.AddAuthorization();
        services.AddSingleton<DummyPassword>();
        services.AddAntiforgery(AccountOptions.Antiforgery);
        services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(AccountOptions.Form);
        services.AddLocalization();
        services.AddRazorPages();
        services.AddOptions<Microsoft.AspNetCore.Mvc.RazorPages.RazorPagesOptions>().Configure<IServiceProvider>((options, provider) =>
        {
            options.RootDirectory = AccountPolicy.PageRoot;
            options.Conventions.Add(new AccountPageConvention(pilot, administrator, browser is not null, managed, recovery, registration is not null, reset is not null, provider.GetService<Federation.FederationProfile>() is not null));
        });
        if (administrator || recovery)
        {
            services.AddIssuerPasskeys();
        }
        if (recovery)
        {
            services.AddOrdinaryRecovery();
            services.AddOrdinarySessions();
            if (reset is not null)
            {
                services.AddSingleton(reset);
                services.AddScoped<SelfService.PublicResetService>();
            }
            if (registration is not null)
            {
                services.AddSingleton(registration);
                services.AddScoped<Registration.RegistrationService>();
            }
        }
        if (pilot)
        {
            AddPilot(services);
        }
        if (administrator)
        {
            AccountSchemes.AddAdministrator(services, pilot);
            services.AddAdministratorMaintenance();
            services.AddAdministratorJourneys();
            services.AddAdministratorGovernance();
            services.AddScoped<IAdministratorJourney, AdministratorJourney>();
            services.AddScoped<IAdministratorSecurityJourney, AdministratorSecurityJourney>();
            services.AddEnrollment().AddMfa().AddRecovery().AddAccountSecurity();
            if (browser is not null)
            {
                services.AddBrowserAccounts(browser);
            }
        }
        if (managed)
        {
            services.AddScoped<IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications.ManagedAuthentication>();
        }
        return services.AddAccountProtection();
    }

    /// <summary>Preserves the pilot's existing scheme, lifetime and default without forwarding administrator tickets.</summary>
    private static void AddPilot(IServiceCollection services)
    {
        services.AddLogin();
        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddCookie(IdentityConstants.ApplicationScheme, options =>
        {
            options.Cookie.Name = PilotProfile.SessionCookie;
            options.Cookie.Path = AccountPolicy.Root;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromSeconds(PilotProfile.SessionSeconds);
            options.SlidingExpiration = false;
        });
    }

    /// <summary>Maps only selectors retained by the explicit account convention and fixed embedded theme assets.</summary>
    internal static WebApplication MapAccounts(this WebApplication app)
    {
        app.MapRazorPages();
        app.MapAccountAssets();
        return app;
    }
}
