using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Accounts.Passkeys;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Installs the ordinary issuer page family in the account-enabled host.</summary>
internal static class Setup
{
    /// <summary>Keeps the browser credential outside all existing authentication defaults and protocol schemes.</summary>
    internal static void AddOrdinarySessions(this IServiceCollection services)
    {
        services.AddLocalization();
        services.AddSingleton<SessionBrowser>();
        services.AddSingleton<FactorTickets>();
        services.AddScoped<FactorService>();
        services.AddOrdinaryPasskeys();
        services.AddOrdinarySessionPolicy();
        services.AddScoped<OrdinarySessionService>();
    }
}
