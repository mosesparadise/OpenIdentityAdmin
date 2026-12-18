using IdentityPlatform.Database;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Partitions independent journal keys even when unrelated events share the same row ID.</summary>
internal enum AuditJournal
{
    Platform = 1, Browser = 2, Ticket = 3
}

/// <summary>Stores only delivery progress. A null due time marks completed handoff and never means abandoned work.</summary>
internal sealed class AuditDispatch
{
    private const string StateCheck = "CK_AuditDispatch_State";
    private const string Platform = "\"Journal\" = 1", Sessions = "\"Journal\" IN (2, 3)";
    private const string Valid = " AND \"Attempts\" BETWEEN 1 AND 6 AND ((\"DueAt\" IS NULL AND \"DeliveredAt\" IS NOT NULL) OR (\"DueAt\" IS NOT NULL AND \"DeliveredAt\" IS NULL))";

    public AuditJournal Journal
    {
        get; set;
    }
    public Guid EventId
    {
        get; set;
    }
    public Guid Revision
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }
    public long? DueAt
    {
        get; set;
    }
    public long? DeliveredAt
    {
        get; set;
    }

    /// <summary>Each owner stores its own ledger. The index supports oldest-due recovery independently of discovery.</summary>
    internal static void Configure(ModelBuilder builder, DatabaseStore store, IDatabaseModelDialect dialect)
    {
        var entry = builder.Entity<AuditDispatch>();
        var journals = store == DatabaseStore.Platform ? Platform : Sessions;
        entry.ToTable(nameof(AuditDispatch), table => table.HasCheckConstraint(StateCheck, dialect.Identifiers(journals + Valid)));
        entry.HasKey(row => new { row.Journal, row.EventId });
        entry.Property(row => row.Revision).IsConcurrencyToken();
        entry.HasIndex(row => new { row.Journal, row.DueAt, row.EventId });
    }
}
