using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Owns bounded ordinary-session storage and verifies every resulting mutation inside its audit transaction.</summary>
internal static class OrdinarySessionLedger
{
    private const string Started = "OrdinarySessionStarted", Ended = "OrdinarySessionEnded", User = "User";
    private const int MaximumRetainedSessions = 65_536;

    /// <summary>Creates a new random ordinary handle and replaces only the prior ordinary ticket from this browser.</summary>
    internal static async Task<OrdinarySessionReceipt?> StartAsync(PlatformDbContext db, PlatformUser user, string? previousHandle,
        TimeProvider clock, CancellationToken token, OrdinaryMaterial? factor = null)
    {
        var rows = db.Set<LocalIdentitySession>();
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        if (await rows.Where(row => EF.Functions.Collate(row.Id, ordinal).StartsWith(OrdinarySessionPolicy.Prefix)).OrderBy(row => row.Id)
            .Skip(MaximumRetainedSessions - 1).AnyAsync(token))
        {
            return null;
        }
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var previous = OrdinarySessionPolicy.IsHandle(previousHandle) ? await FindAsync(db, previousHandle!, clock, token) : null;
        if (previous is not null)
        {
            await RevokeAsync(db, previous, now, token);
        }
        var id = OrdinarySessionPolicy.Prefix + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(OrdinarySessionPolicy.HandleBytes));
        var receipt = new OrdinarySessionReceipt(id, user.UserName!, now, checked(now + OrdinarySessionPolicy.LifetimeSeconds), user.TwoFactorEnabled);
        var subject = user.Id;
        var stamp = Binding(user, factor);
        rows.Add(new LocalIdentitySession { Id = id, UserId = subject, SecurityStamp = stamp, AuthenticatedAt = now, ExpiresAt = receipt.Expires });
        await IdentityChangeAudit.SaveAsync(db, subject, subject, User, Started, Guid.NewGuid(), now, token);
        var stored = await FindAsync(db, id, clock, token);
        if (stored is null || stored.UserId != subject || stored.SecurityStamp != stamp || stored.AuthenticatedAt != now || stored.ExpiresAt != receipt.Expires)
        {
            throw new InvalidDataException();
        }
        if (previous is not null)
        {
            await RequireEndedAsync(db, previous, now, token);
        }
        return receipt;
    }

    /// <summary>Preserves password-only stamps while binding a two-step session to its exact authenticator generation.</summary>
    internal static string Binding(PlatformUser user, OrdinaryMaterial? factor)
    {
        const string Prefix = "mfa.";
        if (user.TwoFactorEnabled != (factor is not null) || factor is not null && factor.Owner != user.Id)
        {
            throw new FactorUnavailableException();
        }
        return factor is null ? user.SecurityStamp! : Prefix + Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(user.SecurityStamp + factor.Generation.ToString())));
    }

    /// <summary>Resolves only an exact-case, complete ordinary handle within its original absolute lifetime.</summary>
    internal static async Task<LocalIdentitySession?> FindAsync(PlatformDbContext db, string handle, TimeProvider clock, CancellationToken token)
    {
        var row = await db.Set<LocalIdentitySession>().AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == handle, token);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return row is { Revoked: false, EndedAt: null } && row.Id == handle && row.AuthenticatedAt > 0 &&
            row.ExpiresAt - row.AuthenticatedAt == OrdinarySessionPolicy.LifetimeSeconds && row.AuthenticatedAt <= now && now < row.ExpiresAt ? row : null;
    }

    /// <summary>Requires an unchanged live session and persists its end time with exactly one explicit logout audit.</summary>
    internal static async Task<bool> EndAsync(PlatformDbContext db, string handle, TimeProvider clock, CancellationToken token)
    {
        var row = await FindAsync(db, handle, clock, token);
        if (row is null)
        {
            return false;
        }
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (now < row.AuthenticatedAt || now >= row.ExpiresAt)
        {
            return false;
        }
        await RevokeAsync(db, row, now, token);
        await IdentityChangeAudit.SaveAsync(db, row.UserId, row.UserId, User, Ended, Guid.NewGuid(), now, token);
        await RequireEndedAsync(db, row, now, token);
        return true;
    }

    /// <summary>Changes just the observed live session while preserving the original security generation and deadline.</summary>
    private static async Task RevokeAsync(PlatformDbContext db, LocalIdentitySession original, long now, CancellationToken token)
    {
        var updated = await db.Set<LocalIdentitySession>().Where(row => row.Id == original.Id && !row.Revoked && row.EndedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true).SetProperty(row => row.EndedAt, now), token);
        if (updated != 1)
        {
            throw new InvalidDataException();
        }
    }

    /// <summary>Checks the original identity and lifetime independently after native audit persistence.</summary>
    private static async Task RequireEndedAsync(PlatformDbContext db, LocalIdentitySession original, long now, CancellationToken token)
    {
        var ended = await db.Set<LocalIdentitySession>().AsNoTracking().SingleAsync(row => row.Id == original.Id, token);
        if (!ended.Revoked || ended.EndedAt != now || ended.Id != original.Id || ended.UserId != original.UserId ||
            ended.SecurityStamp != original.SecurityStamp || ended.AuthenticatedAt != original.AuthenticatedAt || ended.ExpiresAt != original.ExpiresAt)
        {
            throw new InvalidDataException();
        }
    }
}
