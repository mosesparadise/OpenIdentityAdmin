using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Host.Tests.Features.Capacity;

/// <summary>Exercise the real admission windows against every exchange in the full schedule, with immediate successful publication.</summary>
public sealed class CapacityAdmissionTests
{
    private const int Percent = 100, Balanced = 50, Warmup = 300, Offers = 90_000;

    /// <summary>Check alternating peers, deterministic routing skew, exhaustion and the strict error boundary across warm-up.</summary>
    [Theory]
    [InlineData(Warmup, Balanced, 0, 0, Offers)]
    [InlineData(Warmup, 60, 0, 0, Offers)]
    [InlineData(Warmup, 61, 0, 0, 89_100)]
    [InlineData(Warmup, Percent, 0, 0, 54_000)]
    [InlineData(Warmup, Balanced, 600, 0, 45_000)]
    [InlineData(1, Balanced, 303, 58_960, 89_911)]
    [InlineData(1, Balanced, 303, 59_000, 89_910)]
    [InlineData(1, 59, 33, 0, 89_909)]
    [InlineData(1, 55, 153, 59_200, 89_909)]
    public void Given_FullSchedule_When_RoutingAndMinuteAgeVary_Then_OnlyRealReservationsCount(
        int warmup, int share, int competing, int ageMilliseconds, int expected)
    {
        var primary = new Peer(competing, TimeSpan.FromMilliseconds(ageMilliseconds));
        var secondary = new Peer(0, TimeSpan.Zero);
        var admitted = 0;
        var offers = 0;
        foreach (var offer in new CapacitySchedule(warmup).Offers())
        {
            if (offer.Stream != CapacityStream.Exchange)
            {
                continue;
            }
            var first = share == Balanced ? offer.Node == 0 : Target(offer.Ordinal + 1, share) > Target(offer.Ordinal, share);
            var accepted = (first ? primary : secondary).Admit(offer.Due);
            if (offer.Phase == CapacityPhase.Measurement)
            {
                offers++;
                admitted += accepted ? 1 : 0;
            }
        }
        Assert.Equal(Offers, offers);
        Assert.Equal(expected, admitted);
    }

    /// <summary>Independently apportion the first peer's cumulative exchange count, rounding each prefix up.</summary>
    private static int Target(int offers, int share) => (offers * share + Percent - 1) / Percent;

    /// <summary>Spend competing attempts before any scheduled exchange in each observed minute on one issuer.</summary>
    private sealed class Peer
    {
        private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
        private readonly StorageProbe.ProbeClock clock = new();
        private readonly IssuerAdmissionWindow window;
        private readonly int competing;
        private TimeSpan opened;
        private TimeSpan previous;

        /// <summary>Fix the age of the current window when warm-up begins. Do not reset it at the measurement boundary.</summary>
        internal Peer(int competing, TimeSpan age)
        {
            this.competing = competing;
            window = new IssuerAdmissionWindow(clock);
            opened = -age;
            clock.Advance(age);
            Charge();
        }

        /// <summary>Let the production limiter handle expiry, reservation and one-use credit at the supplied arrival.</summary>
        internal bool Admit(TimeSpan due)
        {
            clock.Advance(due - previous);
            previous = due;
            if (due - opened >= Minute)
            {
                opened = due;
                Charge();
            }
            var credit = window.TryReserve();
            credit?.Invoke();
            return credit is not null;
        }

        /// <summary>Keep uncredited requests charged for the entire current window.</summary>
        private void Charge()
        {
            for (var index = 0; index < competing; index++)
            {
                Assert.NotNull(window.TryReserve());
            }
        }
    }
}
