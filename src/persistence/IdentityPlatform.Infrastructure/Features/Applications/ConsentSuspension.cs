using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Records the latest subject-wide revocation, even when the account has no grants or active credentials.</summary>
internal sealed class ConsentSuspension
{
    private const int DigestLength = 64;

    public string Subject { get; init; } = string.Empty;
    public long Through
    {
        get; set;
    }

    /// <summary>Keep one ordinal digest per subject independently of sessions, factors and application lifecycle.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        var row = builder.Entity<ConsentSuspension>();
        row.HasKey(value => value.Subject);
        row.Property(value => value.Subject).HasMaxLength(DigestLength);
        row.Property(value => value.Through).IsConcurrencyToken();
        row.HasIndex(value => value.Through);
        row.ToTable(nameof(ConsentSuspension));
    }

    /// <summary>Read the sequence advanced by the caller's governance lock. Wall-clock ties cannot restore an approval.</summary>
    internal static Task<long> SequenceAsync(DbContext db, CancellationToken token) =>
        db.Set<AdministratorGovernance>().AsNoTracking().Where(row => row.Id == 1).Select(row => row.Revision).SingleAsync(token);

    /// <summary>Bind review to the revocation history without invalidating previews on unrelated lock acquisitions.</summary>
    internal static async Task<long> LatestAsync(DbContext db, CancellationToken token) =>
        await db.Set<ConsentSuspension>().AsNoTracking().Select(row => (long?)row.Through).MaxAsync(token) ?? 0L;

    /// <summary>Require a strictly newer privileged decision, including after account recovery or re-enrollment.</summary>
    internal static async Task<bool> AllowsAsync(DbContext db, string subject, long approval, CancellationToken token)
    {
        var key = FactorBinding.Digest(subject);
        var marker = await db.Set<ConsentSuspension>().AsNoTracking().SingleOrDefaultAsync(row => row.Subject == key, token);
        return approval > 0 && (marker is null || marker.Subject == key && marker.Through > 0 && marker.Through < approval);
    }

    /// <summary>Serialize with privileged decisions in the original revocation transaction and verify the durable fence.</summary>
    internal static async Task RevokeAsync(DbContext db, string subject, CancellationToken token)
    {
        var sequence = await SequenceAsync(db, token);
        var key = FactorBinding.Digest(subject);
        var marker = await db.Set<ConsentSuspension>().SingleOrDefaultAsync(row => row.Subject == key, token);
        if (db.Database.CurrentTransaction is null || sequence <= 0 || marker is not null &&
            (marker.Subject != key || marker.Through <= 0 || marker.Through > sequence))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (marker is null)
        {
            marker = new ConsentSuspension { Subject = key };
            db.Add(marker);
        }
        marker.Through = sequence;
        await db.SaveChangesAsync(token);
        await RequireSavedAsync(db, key, sequence, token);
    }

    /// <summary>Read after every audit callback while the original governance transaction still owns the subject.</summary>
    internal static async Task RequireCurrentAsync(DbContext db, string subject, CancellationToken token)
    {
        var sequence = await SequenceAsync(db, token);
        await RequireSavedAsync(db, FactorBinding.Digest(subject), sequence, token);
    }

    /// <summary>Reject a missing or modified suspension even if the initially tracked entity still appears correct.</summary>
    private static async Task RequireSavedAsync(DbContext db, string key, long sequence, CancellationToken token)
    {
        var saved = await db.Set<ConsentSuspension>().AsNoTracking().SingleOrDefaultAsync(row => row.Subject == key, token);
        if (db.Database.CurrentTransaction is null || sequence <= 0 || saved?.Subject != key || saved.Through != sequence)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
