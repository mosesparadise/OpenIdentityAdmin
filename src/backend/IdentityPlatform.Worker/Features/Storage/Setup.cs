using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Worker.Composition;
using OpenTelemetry.Metrics;

namespace IdentityPlatform.Worker.Features.Storage;

internal static class Setup
{
    private const string ProviderSetting = "Database:Provider";
    private const string PlatformConnectionSetting = "ConnectionStrings:platform";
    private const string StorageCheck = "storage";
    private const string ReadinessTag = "ready";
    private const int ReadinessSeconds = 5;

    /// <summary>Selects an explicitly registered provider and composes least-privilege storage with bounded readiness.</summary>
    internal static WebApplicationBuilder AddStorage(this WebApplicationBuilder builder)
    {
        var provider = DatabaseProviderRegistration.Providers.Select(builder.Configuration[ProviderSetting]);
        builder.Services.AddIdentityPersistence(provider,
            builder.Configuration[PlatformConnectionSetting] ?? "");
        builder.Services.AddHealthChecks().Add(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckRegistration(
            StorageCheck, services => new SchemaReadinessCheck<PlatformDbContext>(services,
                SchemaCatalog.Platform(provider)), failureStatus: null, tags: [ReadinessTag], timeout: TimeSpan.FromSeconds(ReadinessSeconds)));
        var delivery = builder.Services.AddAuditDelivery<PlatformDbContext>(builder.Configuration);
        builder.Services.AddWorkerDiagnostics(delivery);
        builder.Services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddMeter(QueueMetrics.Worker));
        return builder;
    }
}
