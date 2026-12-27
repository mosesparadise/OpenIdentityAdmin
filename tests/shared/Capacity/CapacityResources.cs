using System.Diagnostics;

namespace IdentityPlatform.Testing.Capacity;

/// <summary>Aggregate counters for the driver process, including any in-process application hosts.</summary>
internal sealed record CapacityProcess(long CpuTicks, long AllocatedBytes, long Gen0, long Gen1, long Gen2,
    long InitialWorkingSetBytes, long FinalWorkingSetBytes);

/// <summary>Read-only database counters keep engine-specific units. No database or server identifiers are exposed.</summary>
internal sealed record CapacityStorage(long? BlockReads, long? BlockHits, long? TempBytes, long? Deadlocks,
    long? FileReadBytes, long? FileWriteBytes, long? ReadStallMs, long? WriteStallMs);

/// <summary>Record two bounded snapshots only. Database reads bracket the process interval and never run during dispatch.</summary>
internal sealed record CapacityResources(string Runtime, int Processors, long ElapsedTicks, long ProbeTicks,
    CapacityProcess? Process, CapacityStorage? Storage)
{
    public bool Complete => ElapsedTicks > 0 && ProbeTicks >= 0 && Process != null && Storage != null;

    /// <summary>Preserve the workload's own result or failure. Return counter gaps explicitly instead of substituting zeros.</summary>
    internal static async Task<(T Result, CapacityResources Resources)> ObserveAsync<T>(Func<Task<T>> workload,
        Func<CancellationToken, Task<StorageReading>> database, CancellationToken token)
    {
        var begin = Stopwatch.GetTimestamp();
        var storage = await TryReadAsync(database, token);
        var process = ProcessReading.Capture();
        var start = Stopwatch.GetTimestamp();
        var result = await workload();
        var stop = Stopwatch.GetTimestamp();
        var after = ProcessReading.Capture();
        var ending = await TryReadAsync(database, token);
        var overhead = Stopwatch.GetElapsedTime(begin, start) + Stopwatch.GetElapsedTime(stop);
        return (result, new(Environment.Version.ToString(), Environment.ProcessorCount, Stopwatch.GetElapsedTime(start, stop).Ticks,
            overhead.Ticks, process?.Delta(after), storage?.Delta(ending)));
    }

    /// <summary>Use a separate deadline for each metadata command. Never include exception messages in diagnostics.</summary>
    private static async Task<StorageReading?> TryReadAsync(Func<CancellationToken, Task<StorageReading>> read, CancellationToken token)
    {
        const int Seconds = 5;
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(Seconds));
            deadline.Token.ThrowIfCancellationRequested();
            var snapshot = await read(deadline.Token);
            return deadline.IsCancellationRequested ? null : snapshot;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }
}

/// <summary>Keep counter baselines private and treat working set as a gauge that can decrease.</summary>
internal sealed record ProcessReading(long Cpu, long Bytes, long Young, long Middle, long Old, long WorkingSet)
{
    private const int OldGeneration = 2;

    /// <summary>Refresh native process counters without requesting a garbage collection or enumerating other processes.</summary>
    internal static ProcessReading? Capture()
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            process.Refresh();
            return new(process.TotalProcessorTime.Ticks, GC.GetTotalAllocatedBytes(), GC.CollectionCount(0),
                GC.CollectionCount(1), GC.CollectionCount(OldGeneration), process.WorkingSet64);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Reject missing or regressing cumulative counters. Multi-core CPU time may exceed elapsed time.</summary>
    internal CapacityProcess? Delta(ProcessReading? end)
    {
        if (end == null || Cpu < 0 || Bytes < 0 || Young < 0 || Middle < 0 || Old < 0 || WorkingSet <= 0 ||
            end.Cpu < Cpu || end.Bytes < Bytes || end.Young < Young || end.Middle < Middle || end.Old < Old || end.WorkingSet <= 0)
        {
            return null;
        }
        return new(end.Cpu - Cpu, end.Bytes - Bytes, end.Young - Young, end.Middle - Middle, end.Old - Old,
            WorkingSet, end.WorkingSet);
    }
}

/// <summary>Compare reset epochs locally and export only deltas in the selected engine's native units.</summary>
internal sealed record StorageReading(bool PostgreSql, long Epoch, long Reads, long HitsOrWrites, long TempOrReadStall, long DeadlocksOrWriteStall)
{
    /// <summary>Discard incompatible engines, restarts, resets and counter regressions.</summary>
    internal CapacityStorage? Delta(StorageReading? end)
    {
        if (end == null || PostgreSql != end.PostgreSql || Epoch != end.Epoch ||
            Reads < 0 || HitsOrWrites < 0 || TempOrReadStall < 0 || DeadlocksOrWriteStall < 0 ||
            end.Reads < Reads || end.HitsOrWrites < HitsOrWrites || end.TempOrReadStall < TempOrReadStall ||
            end.DeadlocksOrWriteStall < DeadlocksOrWriteStall)
        {
            return null;
        }
        var reads = end.Reads - Reads;
        var writes = end.HitsOrWrites - HitsOrWrites;
        var temporary = end.TempOrReadStall - TempOrReadStall;
        var waits = end.DeadlocksOrWriteStall - DeadlocksOrWriteStall;
        return PostgreSql ? new(reads, writes, temporary, waits, null, null, null, null) :
            new(null, null, null, null, reads, writes, temporary, waits);
    }
}
