using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Host.Tests.Features.Capacity;

/// <summary>Check every arrival independently of a live service, wall-clock timing or response pacing.</summary>
public sealed class CapacityScheduleTests
{
    private const int Reads = 36_000, Exchanges = 90_000, ReadMs = 50, ExchangeMs = 20;
    private const int Warmup = 3, AlternateWarmup = 17, Ties = 18_000, Nodes = 2;
    private const int Duration = 1_800, OverLimit = 101, WarmupLimit = 300, Thirds = 3;
    private static readonly TimeSpan Origin = TimeSpan.FromDays(1);

    /// <summary>Require both streams on every tie and exact node balance throughout the half-open window.</summary>
    [Fact]
    public void Given_ReferenceWorkload_When_MergingStreams_Then_EveryScheduledSlotAndTieIsPreserved()
    {
        var schedule = new CapacitySchedule(Warmup);
        Assert.True(schedule.Reference);
        var slots = schedule.Offers().Where(slot => slot.Phase == CapacityPhase.Measurement).ToArray();
        Assert.Equal(Reads + Exchanges, slots.Length);
        var management = 0;
        var exchange = 0;
        var ties = 0;
        var start = TimeSpan.FromSeconds(Warmup);
        var previous = TimeSpan.Zero;
        foreach (var slot in slots)
        {
            var read = slot.Stream == CapacityStream.Management;
            var ordinal = read ? management++ : exchange++;
            Assert.Equal(ordinal, slot.Ordinal);
            Assert.Equal(ordinal % Nodes, slot.Node);
            Assert.Equal(start + TimeSpan.FromMilliseconds(ordinal * (read ? ReadMs : ExchangeMs)), slot.Due);
            Assert.True(slot.Due >= previous && slot.Due < schedule.End);
            if (slot.Due == previous)
            {
                ties++;
            }
            previous = slot.Due;
        }
        Assert.Equal(Reads, management);
        Assert.Equal(Exchanges, exchange);
        Assert.Equal(Ties, ties);
    }

    /// <summary>Changing warm-up affects only the absolute origin of the measured window.</summary>
    [Fact]
    public void Given_DifferentWarmups_When_SchedulingAnIsolatedStream_Then_PhaseBoundariesStayDistinct()
    {
        foreach (var warmup in new[] { 0, Warmup, AlternateWarmup })
        {
            var schedule = new CapacitySchedule(warmup, 1, 0, Thirds);
            Assert.False(schedule.Reference);
            var slots = schedule.Offers().ToArray();
            Assert.Equal(warmup * Thirds, slots.Count(slot => slot.Phase == CapacityPhase.Warmup));
            var measured = slots.Where(slot => slot.Phase == CapacityPhase.Measurement).ToArray();
            Assert.Equal(Thirds, measured.Length);
            Assert.All(measured, (slot, index) =>
            {
                Assert.Equal(CapacityStream.Exchange, slot.Stream);
                Assert.Equal(TimeSpan.FromSeconds(warmup) + TimeSpan.FromTicks(index * TimeSpan.TicksPerSecond / Thirds), slot.Due);
            });
            Assert.Single(slots, slot => slot.Due == TimeSpan.FromSeconds(warmup));
        }
    }

    /// <summary>Jump across the phase boundary with pending arrivals and check original due times and final drain boundary.</summary>
    [Fact]
    public async Task Given_LateWakeup_When_BothStreamsAreDue_Then_OffersKeepTheirOriginalDeadlines()
    {
        var clock = new ControlledProbeClock();
        clock.Advance(Origin);
        var timeline = new CapacityTimeline(clock);
        var schedule = new CapacitySchedule(1, 1);
        var actual = new List<CapacityOffer>();
        var running = schedule.RunAsync(timeline, actual.Add, TestContext.Current.CancellationToken);
        Assert.Equal(2, actual.Count);
        Assert.False(running.IsCompleted);
        clock.Advance(schedule.End);
        await running.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(schedule.Offers(), actual);
        Assert.Equal(schedule.End, timeline.Elapsed);
    }

    /// <summary>Cancel before the next offer and require a visible cancellation without an early arrival.</summary>
    [Fact]
    public async Task Given_PendingTimer_When_Cancelling_Then_NoEarlyOfferEscapes()
    {
        using var cancellation = new CancellationTokenSource();
        var clock = new ControlledProbeClock();
        var seen = new List<CapacityOffer>();
        var running = new CapacitySchedule(0, 1, 1, 0).RunAsync(new(clock), seen.Add, cancellation.Token);
        clock.Advance(TimeSpan.FromSeconds(1) - TimeSpan.FromTicks(1));
        Assert.False(running.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Single(seen);
    }

    /// <summary>Reject empty, negative and unbounded schedules before allocating timers or sending work.</summary>
    [Fact]
    public void Given_InvalidSchedule_When_ConfiguringPhases_Then_RejectBeforeDispatch()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(WarmupLimit + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(0, Duration + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(0, 1, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(0, 1, OverLimit, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacitySchedule(0, 1, 0, OverLimit));
    }
}
