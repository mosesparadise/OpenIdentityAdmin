using System.Diagnostics;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Measure the issuer's two retained-state checks without issuing credentials or persisting a lock revision.</summary>
internal static class CapacityBudget
{
    private const int Samples = 6, HistoricalTokensPerApplication = 2;
    private const long ReaderAdvances = 5;
    internal sealed record Sample(long LockTicks, long FirstTicks, long SecondTicks, long CleanupTicks, long FirstReads, long SecondReads);

    internal sealed record Series(ManagedNativeBudget Expected, Sample[] Samples, CapacityResources Resources);

    /// <summary>Use runtime grants and production ownership for every sample. The observer brackets the entire series.</summary>
    internal static async Task<Series> RecordAsync(BootstrapDatabase lease, PlatformDbContext admin, CapacityStorageProbe probe,
        int applications, CancellationToken token)
    {
        var reads = new ManagedHistoryReads();
        var services = new ServiceCollection().AddLogging(logging => logging.ClearProviders())
            .AddIdentityPersistence(admin.GetDatabaseProvider(), lease.RuntimeConnection)
            .AddProtocolStorageOwnership();
        services.ConfigureDbContext<PlatformDbContext>(options => options.AddInterceptors(reads));
        await using var runtime = services.BuildServiceProvider(validateScopes: true);
        var factory = runtime.GetRequiredService<IServiceScopeFactory>();
        var revisions = admin.Set<AdministratorGovernance>().Select(row => row.Revision);
        var revision = await revisions.SingleAsync(token);
        var expected = new ManagedNativeBudget(applications * HistoricalTokensPerApplication, 0, 0, 0, 0);
        var (samples, resources) = await CapacityResources.ObserveAsync(async () =>
        {
            var results = new Sample[Samples];
            for (var index = 0; index < Samples; index++)
            {
                results[index] = await MeasureAsync(factory, reads, expected, token);
            }
            return results;
        }, probe.ReadAsync, token);
        Assert.True(resources.Complete);
        Assert.Equal(revision, await revisions.SingleAsync(token));
        return new(expected, samples, resources);
    }

    /// <summary>Time lock acquisition, each budget read and rollback separately. Count two single-row results and three end probes.</summary>
    private static async Task<Sample> MeasureAsync(IServiceScopeFactory factory, ManagedHistoryReads reads, ManagedNativeBudget expected, CancellationToken token)
    {
        await using var scope = await ProtocolStorageScope.OpenAsync(factory, token);
        long start, acquired, middle, end, firstReads, secondReads;
        ManagedNativeBudget first, second;
        await using (await ProtocolStorageTransaction.OpenAsync(scope.Owner))
        {
            reads.Reset();
            start = Stopwatch.GetTimestamp();
            await ManagedRegistration.LockAsync(scope, token);
            acquired = Stopwatch.GetTimestamp();
            first = await ManagedNativeBudget.ReadAsync(scope, CapacityJournal.End, token);
            middle = Stopwatch.GetTimestamp();
            firstReads = reads.Reset();
            second = await ManagedNativeBudget.ReadAsync(scope, CapacityJournal.End, token);
            end = Stopwatch.GetTimestamp();
            secondReads = reads.Reset();
        }
        var cleanup = Stopwatch.GetElapsedTime(end);
        Assert.Equal(expected, first);
        Assert.Equal(expected, second);
        Assert.Equal(ReaderAdvances, firstReads);
        Assert.Equal(ReaderAdvances, secondReads);
        return new(Stopwatch.GetElapsedTime(start, acquired).Ticks, Stopwatch.GetElapsedTime(acquired, middle).Ticks,
            Stopwatch.GetElapsedTime(middle, end).Ticks, cleanup.Ticks, firstReads, secondReads);
    }
}
