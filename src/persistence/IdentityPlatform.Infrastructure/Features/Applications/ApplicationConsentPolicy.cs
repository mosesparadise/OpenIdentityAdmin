using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Owns the consent decision independently of client edits, credentials and remembered user grants.</summary>
internal sealed class ApplicationConsentPolicy
{
    private const string Explicit = "explicit";
    private const long InitialRevision = 1;
    private const string Constraint = "CK_ApplicationConsentPolicy_Decision";
    private const int DecisionLimit = 65536;
    private const string DecisionShape = """
        ("Mode" = 'explicit' AND RIGHT("Mode", 1) = 't' AND "Revision" = 1 AND "Decision" IS NULL)
        OR ("Revision" > 1 AND "Decision" IS NOT NULL AND
            (("Mode" = 'explicit' AND RIGHT("Mode", 1) = 't') OR ("Mode" = 'first-party' AND RIGHT("Mode", 1) = 'y')
            OR ("Mode" = 'external' AND RIGHT("Mode", 1) = 'l')))
        """;
    private const int ModeLength = 32;

    public required string ApplicationId
    {
        get; init;
    }
    public string Mode { get; set; } = Explicit;
    public long Revision { get; set; } = InitialRevision;

    public string? Decision
    {
        get; set;
    }

    /// <summary>Hashes the exact persisted state including the owning application to prevent accidental substitution.</summary>
    internal string Fingerprint() => FactorBinding.Digest(new { ApplicationId, Mode, Revision, Decision });

    /// <summary>Requires a valid stored decision and its independent audit witness before reading any changed policy.</summary>
    internal async Task<ConsentDecision?> ReadAsync(DbContext database, CancellationToken token)
    {
        if (Revision == InitialRevision && Mode == Explicit && Decision is null)
        {
            return null;
        }
        var decision = JsonSerializer.Deserialize<ConsentDecision>(Decision ?? throw new InvalidDataException()) ?? throw new InvalidDataException();
        var audit = await database.Set<ApplicationConsentAudit>().AsNoTracking().SingleAsync(row => row.AuditId == decision.AuditId, token);
        if (Revision <= InitialRevision || audit.Revision != Revision || audit.Digest != Fingerprint() ||
            !ConsentRules.Population(Mode, decision.Accounts.Select(account => account.Id).ToArray()))
        {
            throw new InvalidDataException();
        }
        return decision;
    }

    /// <summary>Only confidential authorization-code web clients have an independent consent decision.</summary>
    internal static bool AppliesTo(string? profile) => profile is ApplicationEditorRules.Profile or ApplicationKeyApproval.WebProfile;

    /// <summary>Read under the caller's governance lock, bypassing tracked rows and provider-specific padded equality.</summary>
    internal static async ValueTask<bool> IsExplicitAsync(ProtocolStorageScope scope, string id, CancellationToken token)
    {
        return await scope.Owner.RunAsync(async current =>
        {
            var database = scope.Owner.Database;
            var policy = await database.Set<ApplicationConsentPolicy>().AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, current);
            if (policy?.ApplicationId != id || policy.Mode != Explicit)
            {
                return false;
            }
            await policy.ReadAsync(database, current);
            return true;
        }, token);
    }

    /// <summary>Verifies independent defaults on a newly registered web application, including a cloned destination.</summary>
    internal static ValueTask<bool> HasInitialAsync(ProtocolStorageScope scope, string id, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var database = scope.Owner.Database;
            var policy = await database.Set<ApplicationConsentPolicy>().AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, current);
            await ApplicationOfflinePolicy.RequireDisabledAsync(database, id, current);
            return policy?.ApplicationId == id && policy.Mode == Explicit && policy.Revision == InitialRevision && policy.Decision is null;
        }, token);

    /// <summary>Check the complete source decision independently before and after cloning without transferring it.</summary>
    internal static ValueTask<string> ReadFingerprintAsync(ProtocolStorageScope scope, string id, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var db = scope.Owner.Database;
            await ApplicationOfflinePolicy.RequireDisabledAsync(db, id, current);
            var row = await db.Set<ApplicationConsentPolicy>().AsNoTracking().SingleOrDefaultAsync(value => value.ApplicationId == id, current);
            if (row?.ApplicationId != id)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            await row.ReadAsync(db, current);
            return row.Fingerprint();
        }, token);

    /// <summary>Distinguish the original explicit policy from every subsequent audited decision.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<ApplicationConsentPolicy>();
        ApplicationConsentAudit.Configure(builder);
        row.HasKey(value => value.ApplicationId);
        row.Property(value => value.Decision).HasMaxLength(DecisionLimit);
        row.Property(value => value.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength);
        row.Property(value => value.Mode).HasMaxLength(ModeLength);
        row.Property(value => value.Revision).IsConcurrencyToken();
        row.HasOne<ApplicationPolicy>().WithOne().HasForeignKey<ApplicationConsentPolicy>(value => value.ApplicationId).OnDelete(DeleteBehavior.Restrict);
        row.ToTable(nameof(ApplicationConsentPolicy), table => table.HasCheckConstraint(Constraint, dialect.Identifiers(DecisionShape)));
        if (dialect.IdentityOrdinalCollation is { } ordinal)
        {
            row.Property(value => value.ApplicationId).UseCollation(ordinal);
            row.Property(value => value.Mode).UseCollation(ordinal);
        }
    }
}
