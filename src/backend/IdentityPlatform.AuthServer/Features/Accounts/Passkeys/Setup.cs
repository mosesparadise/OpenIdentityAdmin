using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Uses the validated issuer as the sole authority for discoverable issuer passkeys.</summary>
internal static class Setup
{
    private const string Required = "required";

    /// <summary>Registers ordinary account handlers only when their feature is enabled.</summary>
    internal static void AddOrdinaryPasskeys(this IServiceCollection services)
    {
        services.AddScoped<PasskeyManagement>();
        services.AddScoped<PasskeyAdmission>();
    }

    /// <summary>Requires device verification on both ceremonies and forbids related origins and embedded callers.</summary>
    internal static void AddIssuerPasskeys(this IServiceCollection services)
    {
        services.AddLocalization();
        services.AddSingleton<PasskeyTickets>();
        services.AddOptions<IdentityPasskeyOptions>().Configure<FactorProtectionOptions>((settings, profile) =>
        {
            var origin = profile.Issuer.GetLeftPart(UriPartial.Authority);
            settings.ServerDomain = profile.Issuer.IdnHost;
            settings.ResidentKeyRequirement = Required;
            settings.UserVerificationRequirement = Required;
            settings.AuthenticatorTimeout = PasskeyTickets.Lifetime;
            settings.ValidateOrigin = data => ValueTask.FromResult(!data.CrossOrigin && data.TopOrigin is null &&
                data.Origin == origin && data.HttpContext.Request.IsHttps &&
                string.Equals(data.HttpContext.Request.Host.Value, profile.Issuer.Authority, StringComparison.OrdinalIgnoreCase));
        });
    }
}
