using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

/// <summary>Keep platform jobs active independently of the optional handoff.</summary>
internal static class Setup
{
    /// <summary>Observe only this host's four durable job queues and its enabled ledger.</summary>
    internal static void AddWorkerDiagnostics(this IServiceCollection services, bool delivery)
    {
        WorkQueue[] jobs = [WorkQueue.ApplicationGrants, WorkQueue.SubjectGrants, WorkQueue.CatalogueDeletion, WorkQueue.AccountDeletion];
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new QueueMetrics(QueueMetrics.Worker, provider.GetRequiredService<TimeProvider>(),
            delivery ? [.. jobs, WorkQueue.Platform] : jobs));
        services.AddHostedService<QueueSampler<PlatformDbContext>>();
    }

    /// <summary>Use only the session store for an enabled BFF publisher.</summary>
    internal static void AddSessionDiagnostics(this IServiceCollection services)
    {
        services.AddSingleton(provider => new QueueMetrics(QueueMetrics.Sessions, provider.GetRequiredService<TimeProvider>(),
            WorkQueue.Browser, WorkQueue.Ticket));
        services.AddHostedService<QueueSampler<AdminSessionDbContext>>();
    }
}
