namespace IdentityPlatform.Testing.Capacity;

/// <summary>Fixed categories avoid retaining request, response, exception or credential data.</summary>
internal enum CapacityOutcome
{
    Fault, Success, Throttled, Denied, Malformed, SecurityFailure, Transport, Timeout, Cancelled, Late, Busy, Unfinished
}

/// <summary>Only attempted operations have service timestamps. A stalled attempt has no completion observation.</summary>
internal sealed record CapacitySample(CapacityOffer Offer, CapacityOutcome Outcome, TimeSpan? Started = null, TimeSpan? Finished = null);

/// <summary>Immutable observations survive the bounded drain. Retain ownership of a stalled fixture until cleanup completes.</summary>
internal sealed record CapacityRun(IReadOnlyList<CapacitySample> Samples, int Peak, bool Drained, bool Cancelled, Task Cleanup);

/// <summary>Admit once without queuing behind busy workers. Bound both active work and the time spent waiting for cleanup.</summary>
internal sealed class CapacityDriver
{
    private const int MaximumWorkers = 256;
    private static readonly TimeSpan MaximumTimeout = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Grace = TimeSpan.FromSeconds(1);
    private readonly Lock sync = new();
    private readonly Dictionary<CapacityOffer, Flight> active = [];
    private readonly Dictionary<CapacityOffer, CapacitySample> completed = [];
    private readonly CapacitySchedule schedule;
    private readonly TimeProvider clock;
    private readonly int limit;
    private readonly TimeSpan timeout;
    private int peak;
    private int used;
    private bool closed;

    /// <summary>One bounded run owns its outstanding operations and its result snapshot.</summary>
    internal CapacityDriver(CapacitySchedule schedule, TimeProvider clock, int limit, TimeSpan timeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaximumWorkers);
        ArgumentOutOfRangeException.ThrowIfLessThan(timeout, TimeSpan.FromMilliseconds(1));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(timeout, MaximumTimeout);
        this.schedule = schedule;
        this.clock = clock;
        this.limit = limit;
        this.timeout = timeout;
    }

    /// <summary>Account for the entire original schedule even when cancellation interrupts an absolute wait.</summary>
    internal async Task<CapacityRun> RunAsync(Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token)
    {
        if (Interlocked.Exchange(ref used, 1) != 0)
        {
            throw new InvalidOperationException();
        }
        var timeline = new CapacityTimeline(clock);
        try
        {
            await schedule.RunAsync(timeline, offer => Admit(offer, timeline, operation, token), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Unvisited offers are classified in the snapshot below.
        }
        var elapsed = timeline.Elapsed;
        var deadline = (elapsed < schedule.End ? elapsed : schedule.End) + timeout + Grace;
        Task cleanup;
        lock (sync)
        {
            cleanup = Task.WhenAll(active.Values.Select(flight => flight.Work));
        }
        var remaining = deadline - timeline.Elapsed;
        if (remaining > TimeSpan.Zero)
        {
            try
            {
                await cleanup.WaitAsync(remaining, clock, CancellationToken.None);
            }
            catch (TimeoutException)
            {
                // Remaining workers own their slots until actual exit.
            }
        }
        return Snapshot(cleanup, token.IsCancellationRequested);
    }

    /// <summary>Use the next ordinal, including the exact phase endpoint for the last slot, as an exclusive deadline.</summary>
    internal TimeSpan StartDeadline(CapacityOffer offer)
    {
        var rate = offer.Stream == CapacityStream.Management ? schedule.ReadRate : schedule.ExchangeRate;
        var start = offer.Phase == CapacityPhase.Measurement ? TimeSpan.FromSeconds(schedule.WarmupSeconds) : TimeSpan.Zero;
        return start + TimeSpan.FromTicks(checked((offer.Ordinal + 1) * TimeSpan.TicksPerSecond) / rate);
    }

    /// <summary>Reserve before dispatching. Even synchronous work in a handler must run outside the scheduler.</summary>
    private void Admit(CapacityOffer offer, CapacityTimeline timeline,
        Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token)
    {
        var deadline = StartDeadline(offer);
        lock (sync)
        {
            var now = timeline.Elapsed;
            if (token.IsCancellationRequested || now >= deadline || active.Count >= limit)
            {
                var outcome = token.IsCancellationRequested ? CapacityOutcome.Cancelled :
                    now >= deadline ? CapacityOutcome.Late : CapacityOutcome.Busy;
                completed.Add(offer, new(offer, outcome));
                return;
            }
            var flight = new Flight();
            active.Add(offer, flight);
            peak = Math.Max(peak, active.Count);
            flight.Work = Task.Run(async () =>
            {
                var sample = await ExecuteAsync(offer, timeline, flight, operation, token);
                lock (sync)
                {
                    active.Remove(offer);
                    if (!closed)
                    {
                        completed.Add(offer, sample);
                    }
                }
            }, CancellationToken.None);
        }
    }

    /// <summary>Recheck after dispatch, time the single invocation, and classify even an uncooperative late response.</summary>
    private async Task<CapacitySample> ExecuteAsync(CapacityOffer offer, CapacityTimeline timeline, Flight flight,
        Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token)
    {
        using var deadline = new CancellationTokenSource(timeout, clock);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
        TimeSpan start;
        lock (sync)
        {
            start = timeline.Elapsed;
            if (closed || token.IsCancellationRequested || start >= StartDeadline(offer))
            {
                return new(offer, token.IsCancellationRequested ? CapacityOutcome.Cancelled : CapacityOutcome.Late);
            }
            flight.Started = start;
        }
        var outcome = await InvokeAsync(offer, operation, attempt.Token);
        var finish = timeline.Elapsed;
        if (outcome != CapacityOutcome.SecurityFailure)
        {
            if (token.IsCancellationRequested)
            {
                outcome = CapacityOutcome.Cancelled;
            }
            else if (deadline.IsCancellationRequested || finish - start >= timeout)
            {
                outcome = CapacityOutcome.Timeout;
            }
        }
        return new(offer, outcome, start, finish);
    }

    /// <summary>Map synchronous and asynchronous failures without propagating sensitive details or retrying.</summary>
    private static async Task<CapacityOutcome> InvokeAsync(CapacityOffer offer,
        Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation, CancellationToken token)
    {
        try
        {
            var result = await operation(offer, token);
            return result is CapacityOutcome.Success or CapacityOutcome.Throttled or CapacityOutcome.Denied or
                CapacityOutcome.Malformed or CapacityOutcome.SecurityFailure or CapacityOutcome.Transport ? result : CapacityOutcome.Fault;
        }
        catch (OperationCanceledException)
        {
            return CapacityOutcome.Timeout;
        }
        catch (HttpRequestException)
        {
            return CapacityOutcome.Transport;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return CapacityOutcome.Fault;
        }
    }

    /// <summary>Freeze terminal results once and preserve schedule order even if workers completed out of order.</summary>
    private CapacityRun Snapshot(Task cleanup, bool cancelled)
    {
        lock (sync)
        {
            closed = true;
            foreach (var (offer, flight) in active)
            {
                completed.Add(offer, new(offer, CapacityOutcome.Unfinished, flight.Started));
            }
            var samples = schedule.Offers().Select(offer => completed.TryGetValue(offer, out var sample) ? sample :
                cancelled ? new CapacitySample(offer, CapacityOutcome.Cancelled) : throw new InvalidOperationException()).ToArray();
            return new(Array.AsReadOnly(samples), peak, active.Count == 0 && cleanup.IsCompletedSuccessfully, cancelled, cleanup);
        }
    }

    /// <summary>Track slot ownership independently of whether the operation has actually started.</summary>
    private sealed class Flight
    {
        internal Task Work { get; set; } = Task.CompletedTask;
        internal TimeSpan? Started
        {
            get; set;
        }
    }
}
