using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Retains only the immutable subject for permanent non-reuse after the live account and job details are removed.</summary>
internal sealed class ClosedAccountSubject
{
    internal const string Terminator = ":";
    public string SubjectId { get; set; } = string.Empty;

    /// <summary>Uses the indexed key and a trailing delimiter so SQL Server's padded equality cannot select a different opaque subject.</summary>
    internal static Task<bool> ExistsAsync(PlatformDbContext database, string id, CancellationToken token) =>
        database.Set<ClosedAccountSubject>().AnyAsync(closed => closed.SubjectId == id && closed.SubjectId + Terminator == id + Terminator, token);

    /// <summary>Excludes permanently closed subjects before filtering, pagination, or native authority evaluation.</summary>
    internal static IQueryable<PlatformUser> LiveUsers(PlatformDbContext database)
    {
        var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
        return database.Users.Where(user => !database.Set<ClosedAccountSubject>().Any(closed => closed.SubjectId == EF.Functions.Collate(user.Id, ordinal) &&
            closed.SubjectId + ClosedAccountSubject.Terminator == EF.Functions.Collate(user.Id + ClosedAccountSubject.Terminator, ordinal)));
    }
}

/// <summary>Retains bounded work and reconciliation evidence until the completed job reaches its retention deadline.</summary>
internal sealed class AccountDeletionJob
{
    internal const string TargetType = "User", Accepted = "UserDeletionAccepted", Resumed = "UserDeletionResumed", Completed = "UserDeletionCompleted";
    private const int SubjectLength = 450, VersionLength = 66;
    public string SubjectId { get; set; } = string.Empty;
    public Guid Id
    {
        get; set;
    }
    public string OriginalActorId { get; set; } = string.Empty;
    public string ActorId { get; set; } = string.Empty;
    public string AcceptedVersion { get; set; } = string.Empty;
    public AccountDeletionState State
    {
        get; set;
    }
    public long AcceptedAt
    {
        get; set;
    }
    public long UpdatedAt
    {
        get; set;
    }
    public long Revision
    {
        get; set;
    }

    /// <summary>Keeps the subject reservation independent of the live profile while indexing only bounded worker and receipt lookups.</summary>
    internal static void Configure(ModelBuilder builder, string ordinal)
    {
        var closed = builder.Entity<ClosedAccountSubject>();
        closed.HasKey(subject => subject.SubjectId);
        closed.Property(subject => subject.SubjectId).HasMaxLength(SubjectLength).UseCollation(ordinal);
        var row = builder.Entity<AccountDeletionJob>();
        row.HasOne<ClosedAccountSubject>().WithOne().HasForeignKey<AccountDeletionJob>(job => job.SubjectId).OnDelete(DeleteBehavior.Restrict);
        row.HasKey(job => job.SubjectId);
        row.Property(job => job.SubjectId).HasMaxLength(SubjectLength).UseCollation(ordinal);
        row.Property(job => job.OriginalActorId).HasMaxLength(SubjectLength);
        row.Property(job => job.ActorId).HasMaxLength(SubjectLength);
        row.Property(job => job.AcceptedVersion).HasMaxLength(VersionLength).IsUnicode(false);
        row.Property(job => job.Revision).IsConcurrencyToken();
        row.HasIndex(job => job.Id).IsUnique();
        row.HasIndex(job => new { job.State, job.UpdatedAt, job.Id });
    }
}

/// <summary>Exposes only terminal completion, pending work and explicit operator intervention.</summary>
internal enum AccountDeletionState
{
    Pending, Completed, InterventionRequired
}
