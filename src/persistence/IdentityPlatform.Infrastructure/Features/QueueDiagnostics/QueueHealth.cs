using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

/// <summary>One sampler writes transitions per queue. Concurrent metric readers only inspect immutable snapshots.</summary>
internal sealed class QueueHealth(WorkQueue queue)
{
    private const int DelaySeconds = 300, FailureLimit = 3;
    private const string Stale = "Oldest work for {Queue} reached the delay threshold.";
    private const string Current = "Oldest work for {Queue} is below the delay threshold again.";
    private const string Unavailable = "Repeated observations failed for {Queue}.";
    private const string Available = "Observations resumed for {Queue}.";
    private static readonly Action<ILogger, WorkQueue, Exception?> Delayed =
        LoggerMessage.Define<WorkQueue>(LogLevel.Error, new EventId(2201, nameof(Delayed)), Stale);
    private static readonly Action<ILogger, WorkQueue, Exception?> BelowThreshold =
        LoggerMessage.Define<WorkQueue>(LogLevel.Warning, new EventId(2202, nameof(BelowThreshold)), Current);
    private static readonly Action<ILogger, WorkQueue, Exception?> Failed =
        LoggerMessage.Define<WorkQueue>(LogLevel.Error, new EventId(2203, nameof(Failed)), Unavailable);
    private static readonly Action<ILogger, WorkQueue, Exception?> Restored =
        LoggerMessage.Define<WorkQueue>(LogLevel.Warning, new EventId(2204, nameof(Restored)), Available);
    private volatile QueueSample? last;
    private volatile int failures;

    internal WorkQueue Queue => queue;
    internal QueueSample? Last => last;
    internal bool Healthy => last is not null && failures == 0;

    /// <summary>Publish transitions after updating state. A failing log sink cannot stop the sampler or its host.</summary>
    private void Notify(ILogger logger, Action<ILogger, WorkQueue, Exception?> write)
    {
        try
        {
            write(logger, queue, null);
        }
        catch (Exception)
        {
            // Preserve the independently observable gauge without re-entering this sink.
        }
    }

    /// <summary>Keep the last good observation on errors. A successful read clears only the appropriate conditions.</summary>
    internal void Observe(QueueSample? sample, ILogger logger)
    {
        if (sample is null)
        {
            if (failures < FailureLimit && ++failures == FailureLimit)
            {
                Notify(logger, Failed);
            }
            return;
        }
        var delayed = last?.Delay >= DelaySeconds;
        var wasUnavailable = failures == FailureLimit;
        last = sample;
        failures = 0;
        if (wasUnavailable)
        {
            Notify(logger, Restored);
        }
        if (delayed != (sample.Delay >= DelaySeconds))
        {
            var report = delayed ? BelowThreshold : Delayed;
            Notify(logger, report);
        }
    }
}
