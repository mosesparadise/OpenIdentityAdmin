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
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Measure the issuer's two retained-state checks without issuing credentials or persisting a lock revision.</summary>
internal static class CapacityBudget
{
    private const int Samples = 6, HistoricalTokensPerApplication = 2;
    private const long ReaderAdvances = 5;
    internal sealed record Sample(long LockTicks, long FirstTicks, long SecondTicks, long CleanupTicks, long FirstReads, long SecondReads);

    internal sealed record Series(ManagedNativeBudget Expected, Sample[] Samples, CapacityResources Resources, CapacityCommand.BudgetPlan[] Plans);

    /// <summary>Use the same provider and runtime grants for separate timing and plan capture scopes.</summary>
    private static ServiceProvider Runtime(BootstrapDatabase lease, PlatformDbContext admin, DbCommandInterceptor interceptor)
    {
        var services = new ServiceCollection().AddLogging(logging => logging.ClearProviders())
            .AddIdentityPersistence(admin.GetDatabaseProvider(), lease.RuntimeConnection)
            .AddProtocolStorageOwnership();
        services.ConfigureDbContext<PlatformDbContext>(options => options.AddInterceptors(interceptor));
        return services.BuildServiceProvider(validateScopes: true);
    }

    /// <summary>Capture one additional accounting pass, then replay its three selects after releasing the governance lock.</summary>
    private static async Task<CapacityCommand.BudgetPlan[]> PlansAsync(BootstrapDatabase lease, PlatformDbContext admin,
        ManagedNativeBudget expected, CancellationToken token)
    {
        var capture = new CapacityCommand();
        await using var runtime = Runtime(lease, admin, capture);
        var factory = runtime.GetRequiredService<IServiceScopeFactory>();
        CapacityCommand.BudgetQuery[] queries;
        await using (var scope = await ProtocolStorageScope.OpenAsync(factory, token))
        {
            await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
            await ManagedRegistration.LockAsync(scope, token);
            Assert.Equal(expected, await ManagedNativeBudget.ReadAsync(scope, CapacityJournal.End, token));
            queries = capture.ExpectBudget();
        }
        var plans = await capture.PlansAsync(admin.Database.GetDbConnection(), admin.Database.IsNpgsql(), token);
        Assert.Equal(queries.Length, plans.Count);
        return queries.Zip(plans, (query, plan) => new CapacityCommand.BudgetPlan(query, plan)).ToArray();
    }

    /// <summary>Use runtime grants and production ownership for every sample. The observer brackets the entire series.</summary>
    internal static async Task<Series> RecordAsync(BootstrapDatabase lease, PlatformDbContext admin, CapacityStorageProbe probe,
        int applications, CancellationToken token)
    {
        var reads = new ManagedHistoryReads();
        await using var runtime = Runtime(lease, admin, reads);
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
        var plans = await PlansAsync(lease, admin, expected, token);
        Assert.Equal(revision, await revisions.SingleAsync(token));
        return new(expected, samples, resources, plans);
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
