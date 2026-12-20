using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Only the holder of this exact unexpired revision can commit an evaluation.</summary>
internal sealed record EvaluationLease(string ApplicationId, Guid Revision, long ClaimedAt);

/// <summary>One schedule per application. Claiming commits the next retry time even if the worker never returns.</summary>
internal sealed class ConfigurationJob
{
    internal const int LeaseSeconds = 90, IntervalSeconds = 3600, MaximumAttempts = 3;
    private const string State = "CK_ConfigurationJob_State";
    private const string Valid = """
        "Attempts" BETWEEN 0 AND 3 AND "ClaimedAt" >= 0 AND "DueAt" > "ClaimedAt" AND
        ("CompletedAt" IS NULL OR "CompletedAt" >= 0 AND "CompletedAt" < "DueAt") AND
        ("Attempts" > 0 OR "CompletedAt" IS NOT NULL)
        """;
    public string ApplicationId { get; init; } = string.Empty;
    public Guid Revision
    {
        get; private set;
    }
    public int Attempts
    {
        get; private set;
    }
    public long ClaimedAt
    {
        get; private set;
    }
    public long DueAt
    {
        get; private set;
    }
    public long? CompletedAt
    {
        get; private set;
    }

    /// <summary>Fence initial claims by unique key and subsequent saves and cleanup by portable revision.</summary>
    internal static void Configure(ModelBuilder builder, IDatabaseModelDialect dialect)
    {
        var row = builder.Entity<ConfigurationJob>();
        row.ToTable(nameof(ConfigurationJob), table => table.HasCheckConstraint(State, dialect.Identifiers(Valid)));
        row.HasKey(value => value.ApplicationId);
        row.Property(value => value.ApplicationId).HasMaxLength(ApplicationProjection.IdentifierLength).UseCollation(dialect.IdentityOrdinalCollation);
        row.Property(value => value.Revision).IsConcurrencyToken();
    }

    /// <summary>Reserve before reading any configuration. After the final attempt wait a full interval before a new cycle.</summary>
    internal EvaluationLease? Claim(long now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(now);
        if (now < DueAt)
        {
            return null;
        }
        Attempts = Attempts == MaximumAttempts ? 1 : Attempts + 1;
        Revision = Guid.NewGuid();
        ClaimedAt = now;
        DueAt = checked(now + (Attempts == MaximumAttempts ? IntervalSeconds : LeaseSeconds));
        return new(ApplicationId, Revision, ClaimedAt);
    }

    /// <summary>The cooldown after the last attempt never extends ownership.</summary>
    internal bool Active(long now) => Attempts > 0 && now < checked(ClaimedAt + LeaseSeconds);

    /// <summary>Reject a replaced, completed, expired or time-reversed claim.</summary>
    internal bool Owns(EvaluationLease lease, long now) => ApplicationId == lease.ApplicationId && Revision == lease.Revision &&
        ClaimedAt == lease.ClaimedAt && now >= ClaimedAt && Active(now);

    /// <summary>Consume the lease and schedule the next full interval in the same write as the issue transitions.</summary>
    internal void Complete(EvaluationLease lease, long now)
    {
        if (!Owns(lease, now))
        {
            throw new InvalidOperationException();
        }
        RecordCompletion(now);
    }

    /// <summary>Fence manual checks by observed revision and active worker ownership, independent of the periodic due time.</summary>
    internal bool CanEvaluate(Guid expected, long now) =>
        expected == Revision && now >= ClaimedAt && !(now < CompletedAt) && !Active(now);

    /// <summary>Advance the schedule only after a successful check inside the caller's pending audit transaction.</summary>
    internal void CompleteInteractive(Guid expected, long now)
    {
        if (!CanEvaluate(expected, now))
        {
            throw new InvalidOperationException();
        }
        ClaimedAt = now;
        RecordCompletion(now);
    }

    /// <summary>Invalidate every previous observation on both completion paths.</summary>
    private void RecordCompletion(long now)
    {
        Attempts = 0;
        CompletedAt = now;
        DueAt = checked(now + IntervalSeconds);
        Revision = Guid.NewGuid();
    }
}
