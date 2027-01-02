using System.Diagnostics;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Prove successful authenticated operations bracket an independent authority change on the same running hosts.</summary>
internal static class CapacityBackground
{
    private const int Seconds = 12, Limit = 4, Peers = 2;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    /// <summary>Keep dispatch independent of the mutation and join the workload even if the authority assertion fails.</summary>
    internal static async Task<int> AroundAsync(Func<CapacityOffer, CancellationToken, Task<CapacityOutcome>> operation,
        Func<Task> change, CancellationToken token)
    {
        var ready = Enumerable.Range(0, Peers).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var driver = new CapacityDriver(new(0, Seconds, 1, 0), TimeProvider.System, Limit, Timeout);
        var starts = new long[Seconds];
        var pending = driver.RunAsync(async (offer, current) =>
        {
            starts[offer.Ordinal] = Stopwatch.GetTimestamp();
            var outcome = await operation(offer, current);
            if (outcome == CapacityOutcome.Success)
            {
                ready[offer.Node].TrySetResult();
            }
            return outcome;
        }, token);
        CapacityRun run;
        long end;
        try
        {
            await Task.WhenAll(ready.Select(signal => signal.Task)).WaitAsync(Timeout, token);
            await change();
            end = Stopwatch.GetTimestamp();
        }
        finally
        {
            run = await pending;
            await run.Cleanup.WaitAsync(Timeout, token);
        }
        Assert.True(run.Drained && !run.Cancelled);
        Assert.All(run.Samples, sample => Assert.Equal(CapacityOutcome.Success, sample.Outcome));
        foreach (var peer in Enumerable.Range(0, Peers))
        {
            Assert.Contains(run.Samples, sample => sample.Offer.Node == peer && starts[sample.Offer.Ordinal] > end);
        }
        return run.Samples.Count;
    }
}
