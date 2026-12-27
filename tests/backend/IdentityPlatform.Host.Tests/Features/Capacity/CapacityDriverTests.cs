using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Host.Tests.Features.Capacity;

/// <summary>Exercise single-attempt and lifecycle boundaries without sleeping or depending on endpoint behavior.</summary>
public sealed class CapacityDriverTests
{
    private const int Rate = 4, OverLimit = 257, Both = 2;
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan BeyondDrain = TimeSpan.FromSeconds(10);

    /// <summary>Holding the only slot must suppress simultaneous offers without waiting or retrying the operation.</summary>
    [Fact]
    public async Task Given_SaturatedDriver_When_ResponseStalls_Then_MissesAndOutstandingWorkAreRetained()
    {
        var clock = new ControlledProbeClock();
        var schedule = new CapacitySchedule(1, 1, 1, 1);
        var driver = new CapacityDriver(schedule, clock, 1, Deadline);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<CapacityOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var pending = driver.RunAsync((_, _) =>
        {
            Interlocked.Increment(ref calls);
            entered.TrySetResult();
            return release.Task;
        }, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        clock.Advance(BeyondDrain);
        var report = await pending.WaitAsync(TestContext.Current.CancellationToken);
        release.SetException(new InvalidOperationException());
        await report.Cleanup.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, calls);
        Assert.Equal(1, report.Peak);
        Assert.False(report.Drained);
        Assert.Equal(schedule.Offers(), report.Samples.Select(sample => sample.Offer));
        Assert.Equal([CapacityOutcome.Unfinished, CapacityOutcome.Busy, CapacityOutcome.Late, CapacityOutcome.Late],
            report.Samples.Select(sample => sample.Outcome));
        Assert.Equal(TimeSpan.Zero, report.Samples[0].Started);
        Assert.Null(report.Samples[0].Finished);
    }

    /// <summary>Cancel an active request and retain every future slot, including both phases and both streams.</summary>
    [Fact]
    public async Task Given_InFlightWork_When_Stopping_Then_UnvisitedOffersRemainVisible()
    {
        var clock = new ControlledProbeClock();
        var schedule = new CapacitySchedule(1, 1, Rate, Rate);
        var driver = new CapacityDriver(schedule, clock, 1, Deadline);
        using var cancellation = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = driver.RunAsync(async (_, token) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return CapacityOutcome.Success;
        }, cancellation.Token);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var report = await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(report.Cancelled);
        Assert.True(report.Drained);
        Assert.Single(report.Samples, sample => sample.Started != null);
        Assert.Equal(schedule.Offers(), report.Samples.Select(sample => sample.Offer));
        Assert.All(report.Samples, sample => Assert.True(sample.Outcome is CapacityOutcome.Cancelled or CapacityOutcome.Busy));
        await Assert.ThrowsAsync<InvalidOperationException>(() => driver.RunAsync((_, _) => throw new InvalidOperationException(), cancellation.Token));
    }

    /// <summary>Cancellation before admission must invoke nothing and preserve the full denominator.</summary>
    [Fact]
    public async Task Given_CancelledRun_When_Starting_Then_NoAttemptCanBeMade()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var driver = new CapacityDriver(new(0, 1, Rate, 0), new ControlledProbeClock(), 1, Deadline);
        var report = await driver.RunAsync((_, _) => throw new InvalidOperationException(), cancellation.Token);
        Assert.Equal(0, report.Peak);
        Assert.Equal(Rate, report.Samples.Count);
        Assert.All(report.Samples, sample => Assert.Equal(CapacityOutcome.Cancelled, sample.Outcome));
    }

    /// <summary>Keep a response at the deadline as a timeout even if the underlying handler reported success.</summary>
    [Fact]
    public async Task Given_ExactTimeout_When_HandlerReturnsSuccess_Then_TimeoutWins()
    {
        var clock = new ControlledProbeClock();
        var driver = new CapacityDriver(new(0, 1, 1, 0), clock, 1, Second);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<CapacityOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = driver.RunAsync((_, _) =>
        {
            entered.SetResult();
            return release.Task;
        }, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        clock.Advance(Second);
        release.SetResult(CapacityOutcome.Success);
        var report = await pending.WaitAsync(TestContext.Current.CancellationToken);
        var sample = Assert.Single(report.Samples);
        Assert.Equal(CapacityOutcome.Timeout, sample.Outcome);
        Assert.Equal(Second, sample.Finished);
        Assert.True(report.Drained);
    }

    /// <summary>Both kinds of exceptions must release the slot and produce exactly one failed attempt.</summary>
    [Fact]
    public async Task Given_ThrowingOperations_When_Admitted_Then_NoFailureIsRetried()
    {
        var clock = new ControlledProbeClock();
        var driver = new CapacityDriver(new(0, 1, 1, 1), clock, Rate, Deadline);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var pending = driver.RunAsync((offer, _) =>
        {
            if (Interlocked.Increment(ref calls) == Both)
            {
                entered.SetResult();
            }
            return offer.Stream == CapacityStream.Management ? throw new InvalidOperationException() :
                Task.FromException<CapacityOutcome>(new HttpRequestException());
        }, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        clock.Advance(Second);
        var report = await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, calls);
        Assert.True(report.Drained);
        Assert.Equal([CapacityOutcome.Fault, CapacityOutcome.Transport], report.Samples.Select(sample => sample.Outcome));
    }

    /// <summary>Reject unsafe bounds before dispatching or creating timers.</summary>
    [Fact]
    public void Given_OutOfBoundsLimits_When_ConstructingDriver_Then_RejectTheRun()
    {
        var schedule = new CapacitySchedule(0, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityDriver(schedule, TimeProvider.System, 0, Second));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityDriver(schedule, TimeProvider.System, OverLimit, Second));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityDriver(schedule, TimeProvider.System, 1, TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CapacityDriver(schedule, TimeProvider.System, 1, TimeSpan.MaxValue));
    }
}
