namespace IdentityPlatform.Testing.Capacity;

/// <summary>Nearest-rank latency in TimeSpan ticks. An empty population has no percentile values.</summary>
internal sealed record CapacityLatency(int Count, long P50, long P95, long P99)
{
    private const int Median = 50, Tail = 95, LongTail = 99, Hundred = 100;

    /// <summary>Sort raw observations without interpolation, averaging or rounding to milliseconds.</summary>
    internal static CapacityLatency? From(IEnumerable<long> ticks)
    {
        var sorted = ticks.Order().ToArray();
        return sorted.Length == 0 ? null : new(sorted.Length, Rank(sorted, Median), Rank(sorted, Tail), Rank(sorted, LongTail));
    }

    /// <summary>Convert the ceiling of percentile times count to a zero-based index.</summary>
    private static long Rank(long[] sorted, int percentile) => sorted[(sorted.Length * percentile - 1) / Hundred];
}

/// <summary>Report individual phase and stream outcomes, including completion during drain and work that never started.</summary>
internal sealed record CapacityStreamReport(CapacityPhase Phase, CapacityStream Stream, int Seconds, int Offered, int Started,
    int Completed, int Successful, int CompletedInWindow, int SuccessfulInWindow, IReadOnlyDictionary<CapacityOutcome, int> Outcomes,
    CapacityLatency? Scheduled, CapacityLatency? Service, CapacityLatency? SuccessfulScheduled)
{
    private const int PerThousand = 1_000;
    private const long Limit = 500 * TimeSpan.TicksPerMillisecond;
    public int Missed => Offered - Started;
    public int Errors => Offered - Successful;
    public double SuccessfulPerSecond => (double)SuccessfulInWindow / Seconds;
    public bool BelowLimits => Errors * (long)PerThousand < Offered && Scheduled?.P95 < Limit;

    /// <summary>Only completed attempts have latency. Count every outcome against its original scheduled phase.</summary>
    internal static CapacityStreamReport Summarize(CapacitySchedule schedule,
        IGrouping<(CapacityPhase Phase, CapacityStream Stream), CapacitySample> group)
    {
        var warm = group.Key.Phase == CapacityPhase.Warmup;
        var seconds = warm ? schedule.WarmupSeconds : schedule.Seconds;
        var end = warm ? TimeSpan.FromSeconds(seconds) : schedule.End;
        var completed = group.Where(sample => sample.Finished.HasValue).ToArray();
        var successes = completed.Where(sample => sample.Outcome == CapacityOutcome.Success).ToArray();
        var outcomes = group.GroupBy(sample => sample.Outcome).ToDictionary(items => items.Key, items => items.Count());
        return new(group.Key.Phase, group.Key.Stream, seconds, group.Count(), group.Count(sample => sample.Started.HasValue),
            completed.Length, successes.Length, completed.Count(sample => sample.Finished < end), successes.Count(sample => sample.Finished < end),
            outcomes.AsReadOnly(), CapacityLatency.From(completed.Select(ScheduledTicks)),
            CapacityLatency.From(completed.Select(sample => (sample.Finished!.Value - sample.Started!.Value).Ticks)),
            CapacityLatency.From(successes.Select(ScheduledTicks)));
    }

    /// <summary>Include dispatcher lag in the primary threshold.</summary>
    private static long ScheduledTicks(CapacitySample sample) => (sample.Finished!.Value - sample.Offer.Due).Ticks;
}

/// <summary>Evaluate numerical conditions independently of topology, authentication and the external release decision.</summary>
internal sealed record CapacityReport(int Limit, int Peak, long TimeoutTicks, bool ReferenceSchedule, bool Drained,
    bool Cancelled, bool SecurityFailure, IReadOnlyList<CapacityStreamReport> Streams)
{
    public bool MeetsNumericalTargets => ReferenceSchedule && Drained && !Cancelled && !SecurityFailure &&
        Streams.Where(stream => stream.Phase == CapacityPhase.Measurement).All(stream => stream.BelowLimits);

    /// <summary>Require the exact ordered schedule, including all unstarted offers, before computing any statistics.</summary>
    internal static CapacityReport From(CapacityRun run)
    {
        CapacityDriver.ValidateBounds(run.Limit, run.Timeout);
        if (run.Peak < 0 || run.Peak > run.Limit || run.Drained && !run.Cleanup.IsCompletedSuccessfully)
        {
            throw new InvalidDataException();
        }
        var index = 0;
        foreach (var offer in run.Schedule.Offers())
        {
            if (index >= run.Samples.Count || run.Samples[index].Offer != offer)
            {
                throw new InvalidDataException();
            }
            Validate(run, run.Samples[index++]);
        }
        if (index != run.Samples.Count)
        {
            throw new InvalidDataException();
        }
        var groups = run.Samples.GroupBy(sample => (sample.Offer.Phase, sample.Offer.Stream));
        var streams = groups.Select(group => CapacityStreamReport.Summarize(run.Schedule, group)).ToArray();
        return new(run.Limit, run.Peak, run.Timeout.Ticks, run.Schedule.Reference, run.Drained, run.Cancelled,
            run.Samples.Any(sample => sample.Outcome == CapacityOutcome.SecurityFailure), Array.AsReadOnly(streams));
    }

    /// <summary>Reject impossible start, finish and terminal states. Never fabricate latency for a missing timestamp.</summary>
    private static void Validate(CapacityRun run, CapacitySample sample)
    {
        var start = sample.Started;
        var finish = sample.Finished;
        var valid = sample.Outcome switch
        {
            CapacityOutcome.Busy or CapacityOutcome.Late => !start.HasValue && !finish.HasValue,
            CapacityOutcome.Unfinished => !run.Drained && !finish.HasValue,
            CapacityOutcome.Cancelled => run.Cancelled && start.HasValue == finish.HasValue,
            CapacityOutcome.Timeout or CapacityOutcome.SecurityFailure => start.HasValue && finish.HasValue,
            CapacityOutcome.Success or CapacityOutcome.Throttled or CapacityOutcome.Denied or CapacityOutcome.Malformed or
                CapacityOutcome.Fault or CapacityOutcome.Transport => start.HasValue && finish.HasValue && finish - start < run.Timeout,
            _ => false
        };
        if (!valid || start < sample.Offer.Due || start >= run.Schedule.StartDeadline(sample.Offer) || finish < start ||
            start.HasValue && run.Peak == 0)
        {
            throw new InvalidDataException();
        }
    }
}
