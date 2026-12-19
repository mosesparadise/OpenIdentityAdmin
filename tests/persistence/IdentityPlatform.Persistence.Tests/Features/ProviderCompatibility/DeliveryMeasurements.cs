using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Capture actual delivery counters across a conflicting file, retry, unrelated progress and recovery.</summary>
internal sealed class DeliveryMeasurements : IDisposable
{
    private const int ExpectedOutcomes = 10, FastRetries = 5, PlatformEvents = 2;
    private const string Platform = "Platform", Browser = "Browser", Ticket = "Ticket";
    private const string LostClaim = "Contended";
    private const string Confirmed = "Confirmed", Retry = "Retry", Slow = "SlowRetry";
    private const string Worker = "IdentityPlatform.Worker.Queues", Sessions = "IdentityPlatform.Sessions.Queues";
    private const string Outcomes = "identity.audit.outcomes";
    private readonly MeterListener listener = new();
    private readonly ConcurrentBag<(object? Queue, object? Outcome)> results = [];

    /// <summary>Subscribe before constructing either owner so even the first failed publication is counted.</summary>
    internal DeliveryMeasurements()
    {
        listener.InstrumentPublished = (instrument, target) =>
        {
            if (instrument.Meter.Name is Worker or Sessions && instrument.Name == Outcomes)
            {
                target.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((_, _, tags, _) => results.Add((tags[0].Value, tags[1].Value)));
        listener.Start();
    }

    internal int Confirmations => results.Count(pair => pair.Outcome is Confirmed);
    internal int Contended => results.Count(pair => pair.Outcome is LostClaim);

    /// <summary>Exclude only legitimate claim losers. Even a recovered read failure invalidates a timing run.</summary>
    internal void RequireCleanDrain(int expected)
    {
        Assert.Equal(expected, Confirmations);
        Assert.Equal(expected + Contended, results.Count);
    }

    internal bool SessionConfirmed => results.Any(pair => pair is (Browser, Confirmed)) &&
        results.Any(pair => pair is (Ticket, Confirmed));

    /// <summary>Idle polls, shutdown and waiting between retries must never inflate delivery counts.</summary>
    internal void RequireRecovery()
    {
        Assert.Equal(ExpectedOutcomes, results.Count);
        Assert.Equal(FastRetries, results.Count(pair => pair is (Platform, Retry)));
        Assert.Single(results, pair => pair is (Platform, Slow));
        Assert.Equal(PlatformEvents, results.Count(pair => pair is (Platform, Confirmed)));
        Assert.Single(results, pair => pair is (Browser, Confirmed));
        Assert.Single(results, pair => pair is (Ticket, Confirmed));
    }

    /// <summary>Stop observing immediately when the provider witness is disposed.</summary>
    public void Dispose() => listener.Dispose();
}
