using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Reconciles the manager result with the exact stored native credential before committing account changes.</summary>
internal static class PasskeyPersistence
{
    internal const int MaxCredentialBytes = 900;

    /// <summary>Verifies the complete ceremony before any native key is removed and rejects duplicate identifiers across owners.</summary>
    internal static async Task<UserPasskeyInfo?> AttestAsync(IPasskeyHandler<PlatformUser> handler, UserManager<PlatformUser> manager,
        PlatformUser user, HttpContext context, string state, string credential)
    {
        var result = await handler.PerformAttestationAsync(new()
        {
            HttpContext = context,
            AttestationState = state,
            CredentialJson = credential
        });
        if (!result.Succeeded || result.Passkey.CredentialId.Length is 0 or > MaxCredentialBytes || !result.Passkey.IsUserVerified || result.UserEntity.Id != user.Id ||
            await manager.FindByPasskeyIdAsync(result.Passkey.CredentialId) is not null)
        {
            return null;
        }
        return result.Passkey;
    }

    /// <summary>Applies manager operations in the audited transaction and verifies the exact persisted successor.</summary>
    internal static async Task<PasskeyBinding?> StoreAsync(PlatformDbContext database, UserManager<PlatformUser> manager,
        PlatformUser user, PasskeyBinding? current, UserPasskeyInfo? next, CancellationToken token)
    {
        var existing = await manager.GetPasskeysAsync(user);
        if (current is { } bound)
        {
            if (existing.Count != 1 || PasskeyBinding.Identify(existing[0]) != bound.Fingerprint ||
                !(await manager.RemovePasskeyAsync(user, existing[0].CredentialId)).Succeeded)
            {
                throw new FactorUnavailableException();
            }
        }
        else if (existing.Count != 0)
        {
            throw new FactorUnavailableException();
        }
        var fingerprint = next is null ? null : PasskeyBinding.Identify(next);
        var count = next?.SignCount;
        if (next is not null && !(await manager.AddOrUpdatePasskeyAsync(user, next)).Succeeded)
        {
            throw new FactorUnavailableException();
        }
        await RequireAsync(database, user.Id, fingerprint, count, token);
        return fingerprint is null ? null : new(fingerprint, current?.After ?? 0);
    }

    /// <summary>Rejects unexpected ownership, duplicate records, key substitutions and lost counter updates.</summary>
    internal static async Task RequireAsync(PlatformDbContext db, string subject, string? fingerprint, uint? count, CancellationToken token)
    {
        const int DuplicateThreshold = 2;
        var rows = await db.Set<IdentityUserPasskey<string>>().AsNoTracking().Where(row => row.UserId == subject)
            .Take(DuplicateThreshold).ToArrayAsync(token);
        if (fingerprint is null ? rows.Length != 0 : rows.Length != 1 || rows[0].UserId != subject ||
            PasskeyBinding.Identify(rows[0].CredentialId, rows[0].Data.PublicKey) != fingerprint ||
            rows[0].Data.SignCount != count || !rows[0].Data.IsUserVerified)
        {
            throw new FactorUnavailableException();
        }
    }
}
