using IdentityPlatform.AuthServer.Features.Accounts.Shared;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Exercise both independent ceilings with a deterministic monotonic time source and no request data.</summary>
public sealed class IssuerAdmissionWindowTests
{
    private const int Attempts = 600, Total = 1800, Contenders = 2400, Parallelism = 8, PendingCredits = 2;
    private const long Minute = TimeSpan.TicksPerMinute;

    /// <summary>Unconfirmed attempts exhaust admission despite concurrent duplicate callbacks for one successful response.</summary>
    [Fact]
    public void Given_FullAttemptBudget_When_OneCreditRaces_Then_OnlyOneMoreRequestFits()
    {
        var window = new IssuerAdmissionWindow(new Clock());
        var credit = Reserve(window);
        Fill(window, Attempts - 1);
        Assert.Null(window.TryReserve());
        Parallel.For(0, Contenders, Options(), _ => credit());
        Reserve(window);
        Assert.Null(window.TryReserve());
    }

    /// <summary>Credited requests still consume the finite overall ceiling and each process has its own window.</summary>
    [Fact]
    public void Given_AllSuccessfulMachines_When_TotalIsExhausted_Then_OnlyTheOtherPeerAdmits()
    {
        var clock = new Clock();
        var window = new IssuerAdmissionWindow(clock);
        for (var index = 0; index < Total; index++)
        {
            Reserve(window)();
        }
        Assert.Null(window.TryReserve());
        Reserve(new IssuerAdmissionWindow(clock));
        clock.Now = Minute;
        Reserve(window);
    }

    /// <summary>A stale response after rollover can never return a new caller's permit, even at the exact boundary.</summary>
    [Fact]
    public void Given_DelayedPublication_When_AnotherMinuteStarts_Then_TheNewBudgetCannotBeCredited()
    {
        var clock = new Clock();
        var window = new IssuerAdmissionWindow(clock);
        var late = Reserve(window);
        var expired = Reserve(window);
        Fill(window, Attempts - PendingCredits);
        clock.Now = Minute - 1;
        Assert.Null(window.TryReserve());
        clock.Now = Minute;
        expired();
        Fill(window, Attempts);
        late();
        Assert.Null(window.TryReserve());
    }

    /// <summary>An expired callback establishes the time floor even when no new caller has rolled the window yet.</summary>
    [Fact]
    public void Given_ExpiryObservedThroughCredit_When_TimeRegresses_Then_OtherCreditsCannotReopenTheMinute()
    {
        var clock = new Clock();
        var window = new IssuerAdmissionWindow(clock);
        var expired = Reserve(window);
        var other = Reserve(window);
        Fill(window, Attempts - PendingCredits);
        clock.Now = Minute;
        expired();
        clock.Now = Minute - 1;
        other();
        Assert.Null(window.TryReserve());
        clock.Now = Minute;
        Fill(window, Attempts);
        Assert.Null(window.TryReserve());
    }

    /// <summary>Concurrent reservations never exceed the unconfirmed attempt bound and cannot be queued for a future minute.</summary>
    [Fact]
    public void Given_SimultaneousAttempts_When_ThereAreNoCredits_Then_PreciselyTheAttemptLimitFits()
    {
        var window = new IssuerAdmissionWindow(new Clock());
        var count = 0;
        Parallel.For(0, Contenders, Options(), _ =>
        {
            if (window.TryReserve() is not null)
            {
                Interlocked.Increment(ref count);
            }
        });
        Assert.Equal(Attempts, count);
        Assert.Null(window.TryReserve());
    }

    /// <summary>Clock regression neither admits requests nor allows a rejected credit to be replayed on recovery.</summary>
    [Fact]
    public void Given_TimeRegression_When_AdmissionAndCreditAreAttempted_Then_BothFailClosed()
    {
        var clock = new Clock();
        var window = new IssuerAdmissionWindow(clock);
        clock.Now = Minute - 1;
        var credit = Reserve(window);
        clock.Now = 0;
        Assert.Null(window.TryReserve());
        credit();
        clock.Now = Minute - 1;
        credit();
        Fill(window, Attempts - 1);
        Assert.Null(window.TryReserve());
    }

    /// <summary>Cap the participating workers and propagate cancellation from the native test context.</summary>
    private static ParallelOptions Options() => new()
    {
        MaxDegreeOfParallelism = Parallelism,
        CancellationToken = TestContext.Current.CancellationToken
    };

    /// <summary>Hold a known number of charges without invoking successful publication.</summary>
    private static void Fill(IssuerAdmissionWindow window, int count)
    {
        for (var index = 0; index < count; index++)
        {
            Reserve(window);
        }
    }

    /// <summary>Require an actual reserved slot and retain the exact callback assigned to that request.</summary>
    private static Action Reserve(IssuerAdmissionWindow window) => Assert.IsType<Action>(window.TryReserve());

    /// <summary>Express elapsed time in ticks independently of wall time and timer scheduling.</summary>
    private sealed class Clock : TimeProvider
    {
        internal long Now
        {
            get; set;
        }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        /// <summary>Observe only the caller-controlled monotonic timestamp.</summary>
        public override long GetTimestamp() => Now;
    }
}
