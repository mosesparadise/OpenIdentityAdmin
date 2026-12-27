using System.Text.Json;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Host.Tests.Features.Capacity;

/// <summary>Check counter semantics and safe output under both healthy and unavailable monitoring.</summary>
public sealed class CapacityResourceTests
{
    private const string Canary = "private-observation-canary";
    private const int MaximumBytes = 1_024;
    private static readonly string[] Fields = ["Runtime", "Processors", "ElapsedTicks", "ProbeTicks", "Process", "Storage", "Complete"];
    private static readonly StorageReading Initial = new(true, 100, 10, 20, 30, 40);
    private static readonly StorageReading Final = new(true, 100, 11, 22, 33, 44);
    private static readonly CapacityStorage PostgreSqlDelta = new(1, 2, 3, 4, null, null, null, null);
    private static readonly CapacityStorage SqlServerDelta = new(null, null, null, null, 1, 2, 3, 4);

    /// <summary>Separate engine-specific counters and preserve valid zero deltas.</summary>
    [Fact]
    public void Given_CumulativeReadings_When_CalculatingDeltas_Then_KeepNativeUnits()
    {
        Assert.Equal(PostgreSqlDelta, Initial.Delta(Final));
        var sql = Initial with
        {
            PostgreSql = false
        };
        Assert.Equal(SqlServerDelta, sql.Delta(Final with
        {
            PostgreSql = false
        }));
        Assert.Equal(0, Initial.Delta(Initial)!.TempBytes);
        Assert.Null(Initial.Delta(sql));
        Assert.Null(Initial.Delta(null));
        Assert.Null(Initial.Delta(Final with
        {
            Epoch = 1
        }));
        Assert.Null(Initial.Delta(Final with
        {
            Reads = 0
        }));
        Assert.Null(Final.Delta(Initial));
    }

    /// <summary>Working set is a gauge. Reject negative baselines and decreasing cumulative counters.</summary>
    [Fact]
    public void Given_MemoryRelease_When_ObservingAProcess_Then_WorkingSetCanShrink()
    {
        var start = new ProcessReading(1, 1, 0, 0, 0, MaximumBytes);
        var end = new ProcessReading(MaximumBytes, MaximumBytes, 1, 1, 1, 1);
        var delta = start.Delta(end);
        Assert.NotNull(delta);
        Assert.Equal(MaximumBytes - 1, delta.CpuTicks);
        Assert.Equal(MaximumBytes, delta.InitialWorkingSetBytes);
        Assert.Equal(1, delta.FinalWorkingSetBytes);
        Assert.Null(start.Delta(null));
        Assert.Null(end.Delta(start));
        Assert.Null(start.Delta(end with
        {
            Old = -1
        }));
    }

    /// <summary>Take exactly two snapshots without interleaving observer requests with the timed workload.</summary>
    [Fact]
    public async Task Given_ObservedRun_When_ReadingCounters_Then_ExportOnlyBoundedAggregates()
    {
        var probes = 0;
        var (value, resources) = await CapacityResources.ObserveAsync(async () =>
        {
            Assert.Equal(1, probes);
            await Task.Yield();
            Assert.Equal(1, probes);
            return Canary;
        }, _ => Task.FromResult(++probes == 1 ? Initial : Final), TestContext.Current.CancellationToken);
        Assert.Equal(2, probes);
        Assert.Equal(Canary, value);
        Assert.True(resources.Complete);
        Assert.Equal(Initial.Delta(Final), resources.Storage);
        var json = JsonSerializer.SerializeToUtf8Bytes(resources);
        Assert.InRange(json.Length, 1, MaximumBytes);
        using var document = JsonDocument.Parse(json);
        Assert.Equal(Fields, document.RootElement.EnumerateObject().Select(field => field.Name));
        Assert.DoesNotContain(Canary, document.RootElement.GetRawText(), StringComparison.Ordinal);
    }

    /// <summary>Keep workload outcomes available without exporting monitoring errors or claiming complete evidence.</summary>
    [Fact]
    public async Task Given_ProbeFailure_When_SerializingResults_Then_ExposeOnlyMissingEvidence()
    {
        var (result, resources) = await CapacityResources.ObserveAsync(() => Task.FromResult(1),
            _ => throw new InvalidOperationException(Canary), TestContext.Current.CancellationToken);
        Assert.Equal(1, result);
        Assert.False(resources.Complete);
        Assert.Null(resources.Storage);
        Assert.DoesNotContain(Canary, JsonSerializer.Serialize(resources), StringComparison.Ordinal);
    }
}
