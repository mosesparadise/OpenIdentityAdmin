using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Separates the offline decision from sign-in consent. This schema admits only the initial disabled state.</summary>
internal sealed class ApplicationOfflinePolicy
{
    private const string Disabled = "disabled";
    private const long InitialRevision = 1;
    private const int ModeLength = 32;
    private const string Constraint = "CK_ApplicationOfflinePolicy_Disabled";
    private const string InitialState = """
        "Mode" = 'disabled' AND RIGHT("Mode", 1) = 'd' AND "Revision" = 1
        """;

    public required string ApplicationId
    {
        get; init;
    }
    public string Mode { get; init; } = Disabled;
    public long Revision { get; init; } = InitialRevision;

    /// <summary>Reads the stored decision in the active transaction independently of the tracked creation or clone graph.</summary>
    internal static async Task RequireDisabledAsync(DbContext database, string id, CancellationToken token)
    {
        var row = await database.Set<ApplicationOfflinePolicy>().AsNoTracking().SingleOrDefaultAsync(value => value.ApplicationId == id, token);
        if (row?.ApplicationId != id || row.Mode != Disabled || row.Revision != InitialRevision)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Preserves exact identifiers and prevents deleting a policy owner while its offline decision exists.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<ApplicationOfflinePolicy>();
        row.HasKey(value => value.ApplicationId);
        row.Property(value => value.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength);
        row.Property(value => value.Mode).HasMaxLength(ModeLength);
        row.Property(value => value.Revision).IsConcurrencyToken();
        row.HasOne<ApplicationPolicy>().WithOne().HasForeignKey<ApplicationOfflinePolicy>(value => value.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        row.ToTable(nameof(ApplicationOfflinePolicy), table => table.HasCheckConstraint(Constraint, dialect.Identifiers(InitialState)));
        if (dialect.IdentityOrdinalCollation is { } ordinal)
        {
            row.Property(value => value.ApplicationId).UseCollation(ordinal);
            row.Property(value => value.Mode).UseCollation(ordinal);
        }
    }
}
