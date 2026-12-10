using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Worker.Features.Users;

/// <summary>Composes account deletion using the worker's existing provider and owned protocol storage services.</summary>
internal static class Setup
{
    /// <summary>Adds one bounded durable deletion poller without introducing another host or issuer credentials.</summary>
    internal static WebApplicationBuilder AddAccountDeletionProcessing(this WebApplicationBuilder builder)
    {
        builder.Services.AddAccountDeletionRetention();
        builder.Services.AddScoped<NativeOperation>();
        builder.Services.AddScoped<UserProfileManager>();
        builder.Services.AddHostedService<AccountDeletionWorker>();
        return builder;
    }
}
