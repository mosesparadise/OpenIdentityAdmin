namespace IdentityPlatform.Testing.Capacity;

/// <summary>Separate endpoint populations even when both operations are due at the same instant.</summary>
internal enum CapacityStream
{
    Management, Exchange
}

/// <summary>Identify measurement membership by the original schedule, independent of actual completion time.</summary>
internal enum CapacityPhase
{
    Warmup, Measurement
}

/// <summary>One immutable arrival on the common monotonic timeline. Ordinals restart per stream and phase.</summary>
internal readonly record struct CapacityOffer(CapacityPhase Phase, CapacityStream Stream, int Ordinal, int Node, TimeSpan Due);

/// <summary>Merge two independent open-loop schedules with bounded whole-second phases and no accumulated timer drift.</summary>
internal sealed class CapacitySchedule
{
    internal const int ReferenceSeconds = 1_800, Reads = 20, Exchanges = 50;
    private const int MaximumWarmup = 300, MaximumRate = 100, Nodes = 2;

    internal int WarmupSeconds
    {
        get;
    }
    internal int Seconds
    {
        get;
    }
    internal int ReadRate
    {
        get;
    }
    internal int ExchangeRate
    {
        get;
    }
    internal TimeSpan End => TimeSpan.FromSeconds(WarmupSeconds + Seconds);
    internal bool Reference => WarmupSeconds > 0 && Seconds == ReferenceSeconds && ReadRate == Reads && ExchangeRate == Exchanges;

    /// <summary>Bound diagnostic schedules and allow one stream alone for isolated component measurements.</summary>
    internal CapacitySchedule(int warmupSeconds, int seconds = ReferenceSeconds, int readRate = Reads, int exchangeRate = Exchanges)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(warmupSeconds);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(warmupSeconds, MaximumWarmup);
        ArgumentOutOfRangeException.ThrowIfLessThan(seconds, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(seconds, ReferenceSeconds);
        ArgumentOutOfRangeException.ThrowIfNegative(readRate);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(readRate, MaximumRate);
        ArgumentOutOfRangeException.ThrowIfNegative(exchangeRate);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(exchangeRate, MaximumRate);
        ArgumentOutOfRangeException.ThrowIfZero(readRate + exchangeRate);
        WarmupSeconds = warmupSeconds;
        Seconds = seconds;
        ReadRate = readRate;
        ExchangeRate = exchangeRate;
    }

    /// <summary>Keep the measurement boundary fixed even if the last warm-up response is still in flight.</summary>
    internal IEnumerable<CapacityOffer> Offers() =>
        Window(CapacityPhase.Warmup, 0, WarmupSeconds).Concat(Window(CapacityPhase.Measurement, WarmupSeconds, Seconds));

    /// <summary>Preserve both offers on ties. Node choice never depends on completion order or dispatcher capacity.</summary>
    private IEnumerable<CapacityOffer> Window(CapacityPhase phase, int start, int seconds)
    {
        var management = 0;
        var exchange = 0;
        var offset = TimeSpan.FromSeconds(start);
        while (management < seconds * ReadRate || exchange < seconds * ExchangeRate)
        {
            var read = management < seconds * ReadRate && (exchange == seconds * ExchangeRate ||
                (long)management * ExchangeRate <= (long)exchange * ReadRate);
            var ordinal = read ? management++ : exchange++;
            var rate = read ? ReadRate : ExchangeRate;
            var stream = read ? CapacityStream.Management : CapacityStream.Exchange;
            var due = offset + TimeSpan.FromTicks(checked(ordinal * TimeSpan.TicksPerSecond) / rate);
            yield return new(phase, stream, ordinal, ordinal % Nodes, due);
        }
    }

    /// <summary>Use the next ordinal, including the exact phase endpoint for the last slot, as an exclusive deadline.</summary>
    internal TimeSpan StartDeadline(CapacityOffer offer)
    {
        var rate = offer.Stream == CapacityStream.Management ? ReadRate : ExchangeRate;
        var start = offer.Phase == CapacityPhase.Measurement ? TimeSpan.FromSeconds(WarmupSeconds) : TimeSpan.Zero;
        return start + TimeSpan.FromTicks(checked((offer.Ordinal + 1) * TimeSpan.TicksPerSecond) / rate);
    }

    /// <summary>Offer work to a synchronous admission decision without awaiting a response. Keep the final interval open until its end.</summary>
    internal async Task RunAsync(CapacityTimeline timeline, Action<CapacityOffer> admit, CancellationToken token)
    {
        foreach (var offer in Offers())
        {
            await timeline.WaitAsync(offer.Due, token);
            admit(offer);
        }
        await timeline.WaitAsync(End, token);
    }
}

/// <summary>Anchor all phase offsets and completion observations to one monotonic origin.</summary>
internal sealed class CapacityTimeline(TimeProvider clock)
{
    private readonly long origin = clock.GetTimestamp();
    internal TimeSpan Elapsed => clock.GetElapsedTime(origin);

    /// <summary>Recheck deadlines after every wake-up and avoid spinning on sub-millisecond remainders.</summary>
    internal async ValueTask WaitAsync(TimeSpan due, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var remaining = due - Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                return;
            }
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Ceiling(remaining.TotalMilliseconds)), clock, token);
        }
    }
}
