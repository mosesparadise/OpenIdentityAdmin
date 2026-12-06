using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Persistence;

/// <summary>Coordinates pilot protocol writers without locking authority or native token rows.</summary>
internal sealed class PilotProtocolGate
{
    private const string Unavailable = "Pilot protocol coordination is unavailable.";
    internal const string SingletonId = "first-party-v1";
    private const int IdLength = 32;
    public string Id { get; set; } = SingletonId;

    /// <summary>Seeds only coordination state; a fresh installation gains no application or pilot authority.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var gate = builder.Entity<PilotProtocolGate>();
        gate.Property(row => row.Id).HasMaxLength(IdLength);
        if (dialect.IdentityOrdinalCollation is { } ordinal)
        {
            gate.Property(row => row.Id).UseCollation(ordinal);
        }
        gate.HasData(new PilotProtocolGate());
    }

    /// <summary>A conditional no-op update locks exactly the migration-owned row; absent state is never created by a request.</summary>
    internal static async Task AcquireAsync(PlatformDbContext database, CancellationToken cancellation)
    {
        if (database.Database.CurrentTransaction is null || await database.Set<PilotProtocolGate>()
            .Where(row => row.Id == PilotProtocolGate.SingletonId).ExecuteUpdateAsync(update => update.SetProperty(row => row.Id, row => row.Id), cancellation) != 1)
        {
            throw new InvalidOperationException(Unavailable);
        }
    }
}
