using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Owns the consent decision independently of client edits, credentials and remembered user grants.</summary>
internal sealed class ApplicationConsentPolicy
{
    private const string Explicit = "explicit";
    private const long InitialRevision = 1;
    private const string Constraint = "CK_ApplicationConsentPolicy_Explicit";
    private const string ExplicitOnly = """ "Mode" = 'explicit' AND RIGHT("Mode", 1) = 't' AND "Revision" = 1 """;
    private const int ModeLength = 32;

    public required string ApplicationId
    {
        get; init;
    }
    public string Mode { get; init; } = Explicit;
    public long Revision { get; init; } = InitialRevision;

    /// <summary>Only confidential authorization-code web clients have an independent consent decision.</summary>
    internal static bool AppliesTo(string? profile) => profile is ApplicationEditorRules.Profile or ApplicationKeyApproval.WebProfile;

    /// <summary>Read under the caller's governance lock, bypassing tracked rows and provider-specific padded equality.</summary>
    internal static async ValueTask<bool> IsExplicitAsync(ProtocolStorageScope scope, string id, CancellationToken token)
    {
        var decision = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<ApplicationConsentPolicy>()
            .AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, current), token);
        return decision is { Mode: Explicit, Revision: InitialRevision } && decision.ApplicationId == id;
    }

    /// <summary>Allow exactly one version-one explicit decision per managed application until privileged transitions are supported.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<ApplicationConsentPolicy>();
        row.HasKey(value => value.ApplicationId);
        row.Property(value => value.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength);
        row.Property(value => value.Mode).HasMaxLength(ModeLength);
        row.Property(value => value.Revision).IsConcurrencyToken();
        row.HasOne<ApplicationPolicy>().WithOne().HasForeignKey<ApplicationConsentPolicy>(value => value.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        row.ToTable(nameof(ApplicationConsentPolicy), table => table.HasCheckConstraint(Constraint, dialect.Identifiers(ExplicitOnly)));
        if (dialect.IdentityOrdinalCollation is { } ordinal)
        {
            row.Property(value => value.ApplicationId).UseCollation(ordinal);
            row.Property(value => value.Mode).UseCollation(ordinal);
        }
    }
}
