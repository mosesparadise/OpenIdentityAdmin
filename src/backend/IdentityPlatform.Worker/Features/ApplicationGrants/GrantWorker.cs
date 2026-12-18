using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

namespace IdentityPlatform.Worker.Features.ApplicationGrants;

/// <summary>Polls durable jobs without retaining scopes, live receipts, native entities or submitted credentials between batches.</summary>
internal sealed class GrantWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<GrantWorker> logger, QueueMetrics metrics) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly Action<ILogger, Exception?> QueueUnavailable = LoggerMessage.Define(LogLevel.Warning, new EventId(2101, nameof(QueueUnavailable)), Unavailable);
    private static readonly Action<ILogger, Exception?> BatchUnavailable = LoggerMessage.Define(LogLevel.Warning, new EventId(2102, nameof(BatchUnavailable)), Unavailable);
    private const string Unavailable = "Application grant processing is unavailable; durable status remains authoritative.";

    /// <summary>Bounds each queue and batch operation independently; shutdown cancellation prevents admission of further work.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await PollAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch { QueueUnavailable(logger, null); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    /// <summary>Keep subject processing independent from application work and hide native failure details.</summary>
    private async Task PollSubjectsAsync(CancellationToken token)
    {
        try
        {
            var subjects = await GrantJobQueue.ReadAsync(scopes, clock, token, subjects: true);
            metrics.Poll(WorkQueue.SubjectGrants);
            foreach (var job in subjects)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    await SubjectBatch.ExecuteAsync(scopes, job, clock, token);
                }
                catch (Exception) when (!token.IsCancellationRequested) { BatchUnavailable(logger, null); }
            }
        }
        catch (Exception) when (!token.IsCancellationRequested) { QueueUnavailable(logger, null); }
    }

    /// <summary>A failed candidate cannot hide other queued work; errors expose neither entity identifiers nor native exception text.</summary>
    private async Task PollAsync(CancellationToken token)
    {
        await PollSubjectsAsync(token);
        var applications = await GrantJobQueue.ReadAsync(scopes, clock, token);
        metrics.Poll(WorkQueue.ApplicationGrants);
        foreach (var job in applications)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                await GrantBatchOperation.ExecuteAsync(scopes, job, clock, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch { BatchUnavailable(logger, null); }
        }
    }
}
