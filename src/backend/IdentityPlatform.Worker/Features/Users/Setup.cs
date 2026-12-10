using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Worker.Features.Users;

/// <summary>Composes account deletion and ended issuer-session cleanup using the worker's existing owned storage.</summary>
internal static class Setup
{
    /// <summary>Adds bounded deletion and session-retention processors without introducing another host or issuer credentials.</summary>
    internal static WebApplicationBuilder AddUserProcessing(this WebApplicationBuilder builder)
    {
        builder.Services.AddAccountDeletionRetention();
        builder.Services.AddOrdinarySessionPolicy();
        builder.Services.AddScoped<NativeOperation>();
        builder.Services.AddScoped<UserProfileManager>();
        builder.Services.AddHostedService<AccountDeletionWorker>();
        builder.Services.AddHostedService<OrdinarySessionWorker>();
        return builder;
    }
}
