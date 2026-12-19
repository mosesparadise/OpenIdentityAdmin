using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IdentityPlatform.Worker.Features.ConfigurationHealth;

/// <summary>Only the explicitly selected Worker may persist evaluations. No implicit activation from a diagnostic page setting.</summary>
internal static class Setup
{
    private const string Section = "ConfigurationHealth", Enabled = "Enabled";
    private const string Invalid = "Invalid configuration evaluation settings.";

    /// <summary>Validate the whole feature section at startup and freeze the scheduling decision.</summary>
    internal static WebApplicationBuilder AddConfigurationEvaluation(this WebApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(Section);
        if (!section.Exists())
        {
            return builder;
        }
        if (section.Value is not null || section.GetChildren().Any(option =>
                !string.Equals(option.Key, Enabled, StringComparison.OrdinalIgnoreCase) || option.GetChildren().Any()) ||
            !bool.TryParse(section[Enabled], out var enabled))
        {
            throw new ArgumentException(Invalid);
        }
        if (enabled)
        {
            builder.Services.TryAddSingleton(TimeProvider.System);
            builder.Services.AddHostedService<ConfigurationWorker>();
        }
        return builder;
    }
}
