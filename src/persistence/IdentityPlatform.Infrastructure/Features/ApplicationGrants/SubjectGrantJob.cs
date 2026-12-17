using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ApplicationGrants;

/// <summary>Tracks a fixed decision set independently of disabled application jobs and account lifecycle.</summary>
internal sealed class SubjectGrantJob
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Subject
    {
        get; init;
    }
    public required string Actor
    {
        get; set;
    }
    public required Guid Approval
    {
        get; set;
    }
    public required string Snapshot
    {
        get; init;
    }
    public int Total
    {
        get; init;
    }
    public int Processed
    {
        get; set;
    }
    public long Revision { get; set; } = 1;
    public long Sequence
    {
        get; init;
    }
    public long ObservedAt
    {
        get; set;
    }
    public GrantJobState State { get; set; } = GrantJobState.Queued;
    public GrantJobFailure Failure
    {
        get; set;
    }

    private const int Digest = 64;
    private const string Progress = "CK_SubjectGrantJob_Progress";
    private const string Bounds = "\"Total\" >= \"Processed\" AND \"Processed\" >= 0 AND \"Revision\" > 0 AND \"Sequence\" > 0 AND " +
        "((\"State\" = 4 AND \"Total\" = \"Processed\") OR (\"State\" IN (1,2,3) AND \"Processed\" < \"Total\")) AND " +
        "((\"State\" = 3 AND \"Failure\" BETWEEN 1 AND 4) OR (\"State\" <> 3 AND \"Failure\" = 0))";

    /// <summary>Bind immutable decisions, exact replay keys and progress to the same relational transaction.</summary>
    internal static void Configure(ModelBuilder model, IDatabaseModelDialect dialect)
    {
        var job = model.Entity<SubjectGrantJob>();
        job.ToTable(nameof(SubjectGrantJob), table => table.HasCheckConstraint(Progress, dialect.Identifiers(Bounds)));
        job.HasKey(row => row.Id);
        job.Property(row => row.Revision).IsConcurrencyToken();
        job.Property(row => row.Subject).HasMaxLength(UserDirectoryRules.IdLength);
        job.Property(row => row.Actor).HasMaxLength(UserDirectoryRules.IdLength);
        job.Property(row => row.Snapshot).HasMaxLength(Digest);
        job.HasIndex(row => new { row.Subject, row.Sequence }).IsUnique();
        job.HasIndex(row => new { row.State, row.ObservedAt });
        var target = model.Entity<SubjectGrantTarget>();
        target.ToTable(nameof(SubjectGrantTarget));
        target.HasKey(row => new { row.JobId, row.AuthorizationId });
        target.Property(row => row.AuthorizationId).HasMaxLength(ApplicationProjection.IdentifierLength);
        target.Property(row => row.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength);
        target.HasIndex(row => new { row.AuthorizationId, row.Processed });
        target.HasOne<SubjectGrantJob>().WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
        var approval = model.Entity<SubjectGrantApproval>();
        approval.ToTable(nameof(SubjectGrantApproval));
        approval.HasKey(row => row.RequestKey);
        approval.Property(row => row.RequestHash).HasMaxLength(Digest);
        approval.HasOne<SubjectGrantJob>().WithMany().HasForeignKey(row => row.JobId).OnDelete(DeleteBehavior.Restrict);
        approval.HasOne<SecurityAuditIntent>().WithOne().HasForeignKey<SubjectGrantApproval>(row => row.AuditId).OnDelete(DeleteBehavior.Restrict);
        if (dialect.IdentityOrdinalCollation is { } ordinal)
        {
            job.Property(row => row.Subject).UseCollation(ordinal);
            job.Property(row => row.Actor).UseCollation(ordinal);
            target.Property(row => row.AuthorizationId).UseCollation(ordinal);
            target.Property(row => row.ApplicationId).UseCollation(ordinal);
        }
    }
}

/// <summary>One exact native authorization. Unprocessed IDs deny protocol use even if cleanup stops.</summary>
internal sealed class SubjectGrantTarget
{
    public Guid JobId
    {
        get; init;
    }
    public required string AuthorizationId
    {
        get; init;
    }
    public required string ApplicationId
    {
        get; init;
    }
    public bool Processed
    {
        get; set;
    }

    /// <summary>Check both the immediate family and any remembered approval while governance ownership is held.</summary>
    internal static Task<bool> PendingAsync(DbContext db, string? id, string? parent, CancellationToken token) =>
        id is null && parent is null ? Task.FromResult(false) : db.Set<SubjectGrantTarget>()
            .AnyAsync(row => !row.Processed && (row.AuthorizationId == id || row.AuthorizationId == parent), token);
}

/// <summary>Retains the original actor-bound intent for submission or explicit recovery after a lost response.</summary>
internal sealed class SubjectGrantApproval
{
    public Guid RequestKey
    {
        get; init;
    }
    public Guid JobId
    {
        get; init;
    }
    public Guid AuditId
    {
        get; init;
    }
    public required string RequestHash
    {
        get; init;
    }
}
