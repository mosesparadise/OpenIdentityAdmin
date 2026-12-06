using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IdentityPlatform.Worker.Features.Recovery;

/// <summary>Enables the durable mail worker when the operator configures a delivery transport.</summary>
internal static class Setup
{
    /// <summary>Keeps issuer keys and browser credentials outside the worker process.</summary>
    internal static WebApplicationBuilder AddRecoveryMail(this WebApplicationBuilder builder)
    {
        const string Enabled = "RecoveryMail:Enabled";
        if (builder.Configuration.GetValue<bool>(Enabled))
        {
            builder.Services.TryAddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(new RecoveryMail(builder.Configuration, builder.Environment.IsDevelopment()));
            builder.Services.AddHostedService<RecoveryMailWorker>();
        }
        return builder;
    }
}
