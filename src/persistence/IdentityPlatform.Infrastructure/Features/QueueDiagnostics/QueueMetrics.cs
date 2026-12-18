using System.Diagnostics.Metrics;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;

namespace IdentityPlatform.Infrastructure.Features.QueueDiagnostics;

/// <summary>Host-owned measurements use closed queue and outcome sets. Collection never touches a database or file.</summary>
internal sealed class QueueMetrics : IDisposable
{
    internal const string Worker = "IdentityPlatform.Worker.Queues", Sessions = "IdentityPlatform.Sessions.Queues";
    private const string Label = "queue", Result = "outcome", Seconds = "s";
    private const string Size = "identity.queue.pending", Truncated = "identity.queue.capped", Delay = "identity.queue.delay";
    private const string Available = "identity.queue.available", Age = "identity.queue.sample.age";
    private const string Reads = "identity.queue.polls", Outcomes = "identity.audit.outcomes", Candidates = "identity.audit.discovered";
    private readonly Meter meter;
    private readonly Counter<long> outcomes, polls, discovered;
    internal IReadOnlyList<QueueHealth> Queues
    {
        get;
    }

    /// <summary>Register gauges only for enabled queues. An unobserved queue has no numeric backlog.</summary>
    internal QueueMetrics(string name, TimeProvider clock, params WorkQueue[] queues)
    {
        Queues = queues.Select(queue => new QueueHealth(queue)).ToArray();
        meter = new Meter(name);
        polls = meter.CreateCounter<long>(Reads);
        outcomes = meter.CreateCounter<long>(Outcomes);
        discovered = meter.CreateCounter<long>(Candidates);
        meter.CreateObservableGauge(Available, () => Queues.Select(state => Point(state, state.Healthy ? 1 : 0)));
        meter.CreateObservableGauge(Size, () => Samples(sample => sample.Pending));
        meter.CreateObservableGauge(Truncated, () => Samples(sample => sample.Capped ? 1 : 0));
        meter.CreateObservableGauge(Delay, () => Samples(sample => sample.Delay), Seconds);
        meter.CreateObservableGauge(Age, () => Samples(sample => Math.Max(0, clock.GetUtcNow().ToUnixTimeSeconds() - sample.Observed)), Seconds);
    }

    /// <summary>Expose the age and value of the last successful read even while sampling is degraded.</summary>
    private IEnumerable<Measurement<long>> Samples(Func<QueueSample, long> value)
    {
        foreach (var state in Queues)
        {
            if (state.Last is { } sample)
            {
                yield return Point(state, value(sample));
            }
        }
    }

    /// <summary>Emit a single code-owned label on each queue measurement.</summary>
    private static Measurement<long> Point(QueueHealth state, long value) => new(value, Tag(state.Queue));

    /// <summary>Keep queue names consistent between the ledger sampler and the dispatcher.</summary>
    private static KeyValuePair<string, object?> Tag(WorkQueue queue) => new(Label, queue.ToString());

    /// <summary>Remember successful worker reads including empty polls independently of sampler activity.</summary>
    internal void Poll(WorkQueue queue) => Publish(polls, queue, 1);

    /// <summary>Count missing candidates from a bounded discovery page, including replay after a claim race.</summary>
    internal void Discover(AuditJournal journal, int count)
    {
        var queue = FromJournal(journal);
        Poll(queue);
        Publish(discovered, queue, count);
    }

    /// <summary>Do not treat a competing claim as a failed or completed handoff.</summary>
    internal void Record(AuditJournal journal, DeliveryOutcome outcome) =>
        Publish(outcomes, FromJournal(journal), 1, outcome);

    /// <summary>Meter listeners run synchronously. A broken subscriber must never interrupt processing or a fenced acknowledgement.</summary>
    private static void Publish(Counter<long> counter, WorkQueue queue, int value, DeliveryOutcome? outcome = null)
    {
        try
        {
            if (outcome.HasValue)
            {
                counter.Add(value, Tag(queue), new KeyValuePair<string, object?>(Result, outcome.Value.ToString()));
            }
            else
            {
                counter.Add(value, Tag(queue));
            }
        }
        catch (Exception)
        {
            // Drop this measurement without re-entering a faulty telemetry pipeline.
        }
    }

    /// <summary>Map only known journal partitions to queue labels.</summary>
    private static WorkQueue FromJournal(AuditJournal journal) => journal switch
    {
        AuditJournal.Platform => WorkQueue.Platform,
        AuditJournal.Browser => WorkQueue.Browser,
        AuditJournal.Ticket => WorkQueue.Ticket,
        _ => throw new InvalidOperationException()
    };

    /// <summary>Remove observable callbacks when the owning host exits.</summary>
    public void Dispose() => meter.Dispose();
}

internal enum DeliveryOutcome
{
    Confirmed, Contended, Retry, SlowRetry, Unconfirmed, ReadFailure
}
