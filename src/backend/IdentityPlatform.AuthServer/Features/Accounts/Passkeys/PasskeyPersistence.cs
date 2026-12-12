using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Reconciles the manager result with the exact stored native credential before committing account changes.</summary>
internal static class PasskeyPersistence
{
    /// <summary>Rejects unexpected ownership, duplicate records, key substitutions and lost counter updates.</summary>
    internal static async Task RequireAsync(PlatformDbContext db, string subject, string? fingerprint, uint? count, CancellationToken token)
    {
        const int DuplicateThreshold = 2;
        var rows = await db.Set<IdentityUserPasskey<string>>().AsNoTracking().Where(row => row.UserId == subject)
            .Take(DuplicateThreshold).ToArrayAsync(token);
        if (fingerprint is null ? rows.Length != 0 : rows.Length != 1 || rows[0].UserId != subject ||
            OrdinaryPasskey.Identify(rows[0].CredentialId, rows[0].Data.PublicKey) != fingerprint ||
            rows[0].Data.SignCount != count || !rows[0].Data.IsUserVerified)
        {
            throw new FactorUnavailableException();
        }
    }
}
