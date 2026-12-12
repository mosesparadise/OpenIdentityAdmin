using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IdentityPlatform.Worker.Features.Recovery;

/// <summary>Enables the durable mail worker when the operator configures a delivery transport.</summary>
internal static class Setup
{
    /// <summary>Keeps issuer keys and browser credentials outside the worker process.</summary>
    internal static WebApplicationBuilder AddRecoveryMail(this WebApplicationBuilder builder)
    {
        const string Enabled = "RecoveryMail:Enabled";
        var mail = builder.Configuration.GetValue<bool>(Enabled)
            ? new RecoveryMail(builder.Configuration, builder.Environment.IsDevelopment()) : null;
        var registration = RecoveryMail.ReadRegistration(builder.Configuration, mail);
        var selfService = RecoveryMail.ReadSelfService(builder.Configuration, mail);
        if (selfService is not null)
        {
            builder.Services.AddSingleton(selfService);
        }
        if (mail is not null)
        {
            builder.Services.TryAddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(mail);
            builder.Services.AddHostedService<RecoveryMailWorker>();
        }
        if (registration is not null)
        {
            builder.Services.AddSingleton(registration);
            builder.Services.AddHostedService<RegistrationMailWorker>();
        }
        return builder;
    }
}
