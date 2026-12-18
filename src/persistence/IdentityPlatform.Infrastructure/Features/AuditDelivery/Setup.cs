using IdentityPlatform.Infrastructure.Features.Protection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Enable only the owning host's journals and never infer an output directory.</summary>
internal static class Setup
{
    private const string Enabled = "AuditDelivery:Enabled", DirectorySetting = "AuditDelivery:Directory";
    private const string Invalid = "Audit delivery requires a valid enable flag and a private Linux directory.";

    /// <summary>Leave ordinary hosts and native export inert unless the operator explicitly enables delivery.</summary>
    internal static IServiceCollection AddAuditDelivery<T>(this IServiceCollection services, IConfiguration configuration) where T : DbContext
    {
        var raw = configuration[Enabled];
        if (raw is null || bool.TryParse(raw, out var enabled) && !enabled)
        {
            return services;
        }
        if (!enabled)
        {
            throw new InvalidOperationException(Invalid);
        }
        string directory;
        try
        {
            directory = PrivateStorage.RequireDirectory(configuration[DirectorySetting]);
        }
        catch (Exception) { throw new InvalidOperationException(Invalid); }
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(new AuditSpool(directory));
        return services.AddHostedService<AuditDeliveryWorker<T>>();
    }
}
