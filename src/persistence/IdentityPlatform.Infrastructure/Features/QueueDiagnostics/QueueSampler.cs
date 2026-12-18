using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

/// <summary>Read at a fixed delay independently of job throughput, with one fresh scope per queue.</summary>
internal sealed class QueueSampler<T>(IServiceScopeFactory scopes, QueueMetrics metrics, TimeProvider clock,
    ILogger<QueueSampler<T>> logger) : BackgroundService where T : DbContext
{
    private const int IntervalSeconds = 30, BudgetSeconds = 5;

    /// <summary>Never overlap sampling cycles or run a catch-up burst after an outage.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SampleAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(IntervalSeconds), clock, stoppingToken);
        }
    }

    /// <summary>Keep provider failures local to the affected queue and suppress sensitive error material.</summary>
    internal async Task SampleAsync(CancellationToken token)
    {
        foreach (var state in metrics.Queues)
        {
            token.ThrowIfCancellationRequested();
            QueueSample? sample = null;
            try
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(BudgetSeconds));
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<T>();
                sample = await QueueSample.ReadAsync(db, state.Queue, clock.GetUtcNow().ToUnixTimeSeconds(), deadline.Token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception) { sample = null; }
            token.ThrowIfCancellationRequested();
            state.Observe(sample, logger);
        }
    }
}
