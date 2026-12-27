using System.Data.Common;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Read aggregate counters on the open administrator observer for this disposable database only.</summary>
internal sealed class CapacityStorageProbe(DbConnection connection, bool postgres)
{
    private const int TimeoutSeconds = 3;
    private const int Reads = 1, HitsOrWrites = 2, TemporaryOrReadStall = 3, DeadlocksOrWriteStall = 4;
    private const string PostgreSql = """
        SELECT COALESCE(stats_reset,pg_postmaster_start_time()),blks_read,blks_hit,temp_bytes,deadlocks
        FROM pg_stat_database WHERE datname=current_database()
        """;
    private const string SqlServer = """
        SELECT (SELECT sqlserver_start_time FROM sys.dm_os_sys_info),
            SUM(num_of_bytes_read),SUM(num_of_bytes_written),SUM(io_stall_read_ms),SUM(io_stall_write_ms)
        FROM sys.dm_io_virtual_file_stats(DB_ID(), NULL)
        """;

    /// <summary>Require a single complete provider snapshot and never select request, session or connection details.</summary>
    internal async Task<StorageReading> ReadAsync(CancellationToken token)
    {
        await using var command = connection.CreateCommand();
        command.CommandTimeout = TimeoutSeconds;
        command.CommandText = postgres ? PostgreSql : SqlServer;
        await using var rows = await command.ExecuteReaderAsync(token);
        if (!await rows.ReadAsync(token))
        {
            throw new InvalidDataException();
        }
        var result = new StorageReading(postgres, rows.GetDateTime(0).Ticks, rows.GetInt64(Reads), rows.GetInt64(HitsOrWrites),
            rows.GetInt64(TemporaryOrReadStall), rows.GetInt64(DeadlocksOrWriteStall));
        if (await rows.ReadAsync(token) || await rows.NextResultAsync(token))
        {
            throw new InvalidDataException();
        }
        return result;
    }
}
