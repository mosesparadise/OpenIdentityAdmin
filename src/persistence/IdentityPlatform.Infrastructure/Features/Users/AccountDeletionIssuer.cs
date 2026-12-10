using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Removes subject-bound issuer records which deliberately have no Identity cascade.</summary>
internal static class AccountDeletionIssuer
{
    private const string Sentinel = "|";
    /// <summary>Processes a single finite category; request tokens are scrubbed before their owning references disappear.</summary>
    internal static async Task<bool> RunAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        if (await RemoveAsync(db, db.Set<LoginInteraction>().Where(row => row.CompletedUserId == subject && EF.Functions.Collate(row.CompletedUserId + Sentinel, ordinal) == subject + Sentinel),
            row => row.CompletedUserId == subject, token))
        {
            return true;
        }
        if (await RemoveAsync(db, db.Set<IssuerContinuation>().Where(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel), row => row.UserId == subject, token))
        {
            return true;
        }
        if (await ManagedAsync(db, subject, token))
        {
            return true;
        }
        return await RemoveAsync(db, db.Set<LocalIdentitySession>().Where(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel), row => row.UserId == subject, token);
    }

    /// <summary>Drains scope-reference fan-out before deleting a bounded set of owning interactions.</summary>
    private static async Task<bool> ManagedAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var managed = await db.Set<ManagedLoginInteraction>().Where(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel)
            .OrderBy(row => row.SelectorDigest).Take(AccountDeletionNative.BatchSize).ToArrayAsync(token);
        if (managed.Length != 0)
        {
            if (managed.Any(row => row.UserId != subject))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            var selectors = managed.Select(row => row.SelectorDigest).ToArray();
            var references = await db.Set<ManagedScopeReference>().Where(row => selectors.Contains(row.SelectorDigest))
                .OrderBy(row => row.SelectorDigest).ThenBy(row => row.ScopeId).Take(AccountDeletionNative.BatchSize).ToArrayAsync(token);
            if (references.Any(row => !selectors.Contains(row.SelectorDigest, StringComparer.Ordinal)))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            if (references.Length != 0)
            {
                db.RemoveRange(references);
            }
            else
            {
                db.RemoveRange(managed);
            }
            await db.SaveChangesAsync(token);
            return true;
        }
        return false;
    }

    /// <summary>Rejects collation aliases before deleting only the materialized bounded subject-owned rows.</summary>
    private static async Task<bool> RemoveAsync<T>(PlatformDbContext db, IQueryable<T> query, Func<T, bool> owns, CancellationToken token) where T : class
    {
        var rows = await query.Take(AccountDeletionNative.BatchSize).ToArrayAsync(token);
        if (rows.Any(row => !owns(row)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (rows.Length == 0)
        {
            return false;
        }
        db.RemoveRange(rows);
        await db.SaveChangesAsync(token);
        return true;
    }

    /// <summary>Verifies no subject-bearing issuer row survived a completion save callback.</summary>
    internal static async Task<bool> HasWorkAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        return
        await db.Set<LoginInteraction>().AnyAsync(row => row.CompletedUserId == subject && EF.Functions.Collate(row.CompletedUserId + Sentinel, ordinal) == subject + Sentinel, token) ||
        await db.Set<IssuerContinuation>().AnyAsync(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel, token) ||
        await db.Set<ManagedLoginInteraction>().AnyAsync(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel, token) ||
        await db.Set<LocalIdentitySession>().AnyAsync(row => row.UserId == subject && EF.Functions.Collate(row.UserId + Sentinel, ordinal) == subject + Sentinel, token);
    }
}
