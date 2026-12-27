using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Host.Tests.Features.Capacity;

/// <summary>Independent threshold controls include missing evidence, provider-independent timing and phase boundaries.</summary>
public sealed class CapacityReportTests
{
    private const int Reads = 20, Exchanges = 50, Unknown = 999;
    private static readonly TimeSpan Limit = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);

    /// <summary>Inject observations in exact schedule order without running a timer or a real endpoint.</summary>
    private static CapacityRun Create(CapacitySchedule schedule, Func<CapacityOffer, CapacitySample> select) =>
        new(schedule, Exchanges, Second, schedule.Offers().Select(select).ToArray(), Reads, true, false, Task.CompletedTask);

    /// <summary>Provide a completed attempt with equal service and scheduled latency.</summary>
    private static CapacitySample Success(CapacityOffer offer) => new(offer, CapacityOutcome.Success, offer.Due, offer.Due + Tick);

    /// <summary>Check the exact nearest-rank boundary and explicit absence of observations.</summary>
    [Fact]
    public void Given_UnorderedObservations_When_Ranking_Then_UseCeilingWithoutInterpolation()
    {
        var values = Enumerable.Range(1, Reads).Reverse().Select(value => (long)value);
        var latency = CapacityLatency.From(values);
        Assert.NotNull(latency);
        Assert.Equal(10, latency.P50);
        Assert.Equal(19, latency.P95);
        Assert.Equal(20, latency.P99);
        Assert.Equal(new CapacityLatency(1, 1, 1, 1), CapacityLatency.From([1]));
        Assert.Null(CapacityLatency.From([]));
    }

    /// <summary>Each stream independently enforces strict one-per-thousand and retains failed attempt latency.</summary>
    [Theory]
    [InlineData(35, 89, true)]
    [InlineData(36, 89, false)]
    [InlineData(35, 90, false)]
    public void Given_ReferenceErrors_When_GradingStreams_Then_EqualityFailsWithoutRounding(int readErrors, int exchangeErrors, bool passes)
    {
        var report = CapacityReport.From(Create(new(1), offer =>
        {
            var errors = offer.Stream == CapacityStream.Management ? readErrors : exchangeErrors;
            return offer.Phase == CapacityPhase.Measurement && offer.Ordinal < errors
                ? new(offer, CapacityOutcome.Throttled, offer.Due, offer.Due + Tick) : Success(offer);
        }));
        Assert.Equal(passes, report.MeetsNumericalTargets);
        foreach (var stream in report.Streams.Where(stream => stream.Phase == CapacityPhase.Measurement))
        {
            Assert.Equal(stream.Stream == CapacityStream.Management ? readErrors : exchangeErrors, stream.Errors);
            Assert.Equal(stream.Offered, stream.Scheduled!.Count);
            Assert.Equal(stream.Successful, stream.SuccessfulScheduled!.Count);
        }
    }

    /// <summary>A one-tick delay can fail the scheduled p95 even when service alone remains below 500 ms.</summary>
    [Fact]
    public void Given_DispatchLag_When_ReachingTheLatencyLimit_Then_RejectTheExactTick()
    {
        var schedule = new CapacitySchedule(0, 1, 1, 0);
        var run = Create(schedule, offer => new(offer, CapacityOutcome.Success, offer.Due + Tick, offer.Due + Limit));
        var stream = Assert.Single(CapacityReport.From(run).Streams);
        Assert.Equal(Limit.Ticks, stream.Scheduled!.P95);
        Assert.Equal((Limit - Tick).Ticks, stream.Service!.P95);
        Assert.False(stream.BelowLimits);
        var below = CapacityReport.From(Create(schedule, offer => new(offer, CapacityOutcome.Success, offer.Due, offer.Due + Limit - Tick)));
        Assert.True(Assert.Single(below.Streams).BelowLimits);
        Assert.False(below.MeetsNumericalTargets);
    }

    /// <summary>Keep successes crossing a phase end in their original latency population and out of window throughput.</summary>
    [Fact]
    public void Given_CrossingResponses_When_MeasuringThroughput_Then_ExcludeCompletionsAtTheBoundary()
    {
        var schedule = new CapacitySchedule(1, 1, Reads, 0);
        var report = CapacityReport.From(Create(schedule, offer => offer.Ordinal == Reads - 1
            ? new(offer, CapacityOutcome.Success, offer.Due, schedule.StartDeadline(offer)) : Success(offer)));
        Assert.Equal(2, report.Streams.Count);
        Assert.All(report.Streams, stream =>
        {
            Assert.Equal(Reads, stream.Completed);
            Assert.Equal(Reads - 1, stream.SuccessfulInWindow);
            Assert.Equal(Reads - 1, stream.SuccessfulPerSecond);
        });
    }

    /// <summary>Reject security failures in warm-up and interrupted runs even when measured outcomes otherwise pass.</summary>
    [Fact]
    public void Given_InvalidRun_When_MeasurementsAreSuccessful_Then_TheRunStillFails()
    {
        var run = Create(new(1), Success);
        Assert.False(CapacityReport.From(run with
        {
            Cancelled = true
        }).MeetsNumericalTargets);
        Assert.False(CapacityReport.From(run with
        {
            Drained = false
        }).MeetsNumericalTargets);
        var samples = run.Samples.ToArray();
        samples[0] = samples[0] with
        {
            Outcome = CapacityOutcome.SecurityFailure
        };
        var failed = CapacityReport.From(run with
        {
            Samples = samples
        });
        Assert.True(failed.SecurityFailure);
        Assert.False(failed.MeetsNumericalTargets);
    }

    /// <summary>Full saturation has no service percentile. Every missed arrival is still an error.</summary>
    [Fact]
    public void Given_AllMissed_When_Reporting_Then_NoSyntheticLatencyIsCreated()
    {
        var report = CapacityReport.From(Create(new(0, 1, 0, Exchanges), offer => new(offer, CapacityOutcome.Busy)));
        var stream = Assert.Single(report.Streams);
        Assert.Null(stream.Scheduled);
        Assert.Null(stream.Service);
        Assert.Equal(Exchanges, stream.Missed);
        Assert.Equal(Exchanges, stream.Errors);
        Assert.False(stream.BelowLimits);
    }

    /// <summary>Reject omissions, duplication, substituted nodes and inconsistent outcomes or timestamps.</summary>
    [Fact]
    public void Given_InconsistentEvidence_When_Reporting_Then_RejectBeforeAggregation()
    {
        var run = Create(new(0, 1, 1, 0), Success);
        var sample = Assert.Single(run.Samples);
        Assert.Throws<InvalidDataException>(() => CapacityReport.From(run with { Samples = [] }));
        Assert.Throws<InvalidDataException>(() => CapacityReport.From(run with { Samples = [sample, sample] }));
        foreach (var invalid in new[]
        {
            sample with { Offer = sample.Offer with { Node = 1 } }, sample with { Started = -Tick },
            sample with { Started = Second, Finished = Second }, sample with { Finished = -Tick },
            sample with { Finished = Second }, sample with { Outcome = CapacityOutcome.Unfinished, Finished = null },
            sample with { Outcome = (CapacityOutcome)Unknown }, sample with { Outcome = CapacityOutcome.Late },
            sample with { Outcome = CapacityOutcome.Cancelled }, sample with { Started = null }
        })
        {
            Assert.Throws<InvalidDataException>(() => CapacityReport.From(run with { Samples = [invalid] }));
        }
    }
}
