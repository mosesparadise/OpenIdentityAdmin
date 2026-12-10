using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Administrator.Tests.Fixtures;

/// <summary>Captures the six persisted fields on a first-party session before ordinary issuer sessions existed.</summary>
internal sealed record HistoricalLocalSession(string Id, string UserId, string SecurityStamp, long AuthenticatedAt, long ExpiresAt, bool Revoked)
{
    private const int IdentifierLength = 43;
    private const long PriorExpiry = 2;
    private const string Insert = """
        INSERT INTO "platform"."LocalIdentitySession" ("Id", "UserId", "SecurityStamp", "AuthenticatedAt", "ExpiresAt", "Revoked")
        VALUES ({0}, {1}, {2}, {3}, {4}, {5})
        """;

    /// <summary>Seeds the physical predecessor using its original columns and bound provider parameters.</summary>
    internal static async Task<HistoricalLocalSession> InsertAsync(PlatformDbContext database, string userId, string stamp, CancellationToken token)
    {
        var prior = new HistoricalLocalSession(new string('s', IdentifierLength), userId, stamp, 1, PriorExpiry, false);
        Assert.Equal(1, await database.Database.ExecuteSqlRawAsync(Insert,
            [prior.Id, prior.UserId, prior.SecurityStamp, prior.AuthenticatedAt, prior.ExpiresAt, prior.Revoked], token));
        return prior;
    }

    /// <summary>Orders and projects the complete original session state on either physical schema.</summary>
    internal static Task<HistoricalLocalSession[]> ReadAsync(PlatformDbContext database, CancellationToken token) =>
        database.Set<LocalIdentitySession>().AsNoTracking().OrderBy(row => row.Id)
            .Select(row => new HistoricalLocalSession(row.Id, row.UserId, row.SecurityStamp, row.AuthenticatedAt, row.ExpiresAt, row.Revoked))
            .ToArrayAsync(token);

    /// <summary>Materializes the current entity independently and checks every original value plus the new nullable marker.</summary>
    internal async Task RequireCurrentAsync(PlatformDbContext database, CancellationToken token)
    {
        var current = await database.Set<LocalIdentitySession>().AsNoTracking().SingleAsync(row => row.Id == Id, token);
        var preserved = new HistoricalLocalSession(current.Id, current.UserId, current.SecurityStamp, current.AuthenticatedAt, current.ExpiresAt, current.Revoked);
        Assert.True(this == preserved);
        Assert.Null(current.EndedAt);
    }
}
