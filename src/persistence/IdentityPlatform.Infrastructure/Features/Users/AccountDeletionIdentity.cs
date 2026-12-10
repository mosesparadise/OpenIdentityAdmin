using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Drains unbounded native Identity child collections before the final manager-owned profile deletion.</summary>
internal static class AccountDeletionIdentity
{
    private const string SubjectProperty = "UserId", Sentinel = "|";

    /// <summary>Deletes only one finite child category under the already-held governance and issuance locks.</summary>
    internal static async Task<bool> RunAsync(PlatformDbContext db, string subject, CancellationToken token) =>
        await RemoveAsync<IdentityUserClaim<string>>(db, subject, token) ||
        await RemoveAsync<IdentityUserRole<string>>(db, subject, token) ||
        await RemoveAsync<IdentityUserLogin<string>>(db, subject, token) ||
        await RemoveAsync<IdentityUserToken<string>>(db, subject, token) ||
        await RemoveAsync<IdentityUserPasskey<string>>(db, subject, token) ||
        await RemoveAsync<RecoveryRequest>(db, subject, token);

    /// <summary>Combines indexed candidate selection with exact ordinal and padding isolation on native user references.</summary>
    private static IQueryable<T> Rows<T>(PlatformDbContext db, string subject) where T : class
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        return db.Set<T>().Where(row => EF.Property<string>(row, SubjectProperty) == subject &&
            EF.Functions.Collate(EF.Property<string>(row, SubjectProperty) + Sentinel, ordinal) == subject + Sentinel);
    }

    /// <summary>Uses native mapped keys, never a profile cascade, to remove at most one bounded owned child batch.</summary>
    private static async Task<bool> RemoveAsync<T>(PlatformDbContext db, string subject, CancellationToken token) where T : class
    {
        var key = db.Model.FindEntityType(typeof(T))!.FindPrimaryKey()!.Properties[0].Name;
        var rows = await Rows<T>(db, subject).OrderBy(row => EF.Property<object>(row, key)).Take(AccountDeletionNative.BatchSize).ToArrayAsync(token);
        if (rows.Length == 0)
        {
            return false;
        }
        if (rows.Any(row => db.Entry(row).Property<string>(SubjectProperty).CurrentValue != subject))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        db.RemoveRange(rows);
        await db.SaveChangesAsync(token);
        return true;
    }

    /// <summary>Includes provider-equivalent foreign-key aliases so the final profile cascade cannot bypass the exact cleanup bound.</summary>
    private static IQueryable<T> Related<T>(PlatformDbContext db, string subject) where T : class =>
        db.Set<T>().Where(row => EF.Property<string>(row, SubjectProperty) == subject);

    /// <summary>Proves the final native profile delete cannot fan out across any remaining subject child collection.</summary>
    internal static async Task<bool> HasWorkAsync(PlatformDbContext db, string subject, CancellationToken token) =>
        await Related<IdentityUserClaim<string>>(db, subject).AnyAsync(token) ||
        await Related<IdentityUserRole<string>>(db, subject).AnyAsync(token) ||
        await Related<IdentityUserLogin<string>>(db, subject).AnyAsync(token) ||
        await Related<IdentityUserToken<string>>(db, subject).AnyAsync(token) ||
        await Related<IdentityUserPasskey<string>>(db, subject).AnyAsync(token) ||
        await Related<RecoveryRequest>(db, subject).AnyAsync(token);
}
