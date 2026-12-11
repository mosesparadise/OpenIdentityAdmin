using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Ends the subject’s local issuer sessions within a credential-change or disablement transaction.</summary>
internal static class AccountSessionRevocation
{
    private const int SessionBatchSize = 64;

    /// <summary>Checks provider matches for exact ownership before updating session state under the issuance fence.</summary>
    internal static async Task RevokeAsync(PlatformDbContext db, string subject, long now, CancellationToken token)
    {
        var sessions = db.Set<LocalIdentitySession>().Where(row => row.UserId == subject && !row.Revoked);
        while (true)
        {
            var ids = await sessions.AsNoTracking().Select(row => new { row.Id, row.UserId }).AsAsyncEnumerable()
                .Where(row => row.UserId == subject).Select(row => row.Id).Take(SessionBatchSize).ToArrayAsync(token);
            if (ids.Length == 0)
            {
                return;
            }
            var batch = sessions.Where(row => ids.Contains(row.Id));
            var ordinary = ids.Where(OrdinarySessionPolicy.IsHandle).ToArray();
            var changed = await batch.Where(row => !ordinary.Contains(row.Id)).ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true), token);
            if (ordinary.Length != 0)
            {
                changed += await batch.Where(row => ordinary.Contains(row.Id)).ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true)
                    .SetProperty(row => row.EndedAt, row => row.ExpiresAt < now ? row.ExpiresAt : now), token);
            }
            if (changed != ids.Length)
            {
                throw new InvalidDataException();
            }
        }
    }
}
