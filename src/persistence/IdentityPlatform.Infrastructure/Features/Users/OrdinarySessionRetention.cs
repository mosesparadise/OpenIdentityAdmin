using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Deletes one bounded batch of ended issuer-account sessions after their configured retention has elapsed.</summary>
internal static class OrdinarySessionRetention
{
    internal const int BatchSize = 64;

    /// <summary>Applies the ordinal scheme prefix and inclusive cutoff in the same database command that removes the rows.</summary>
    internal static Task<int> PruneAsync(DbContext database, OrdinarySessionPolicy policy, DateTimeOffset now, CancellationToken token)
    {
        var cutoff = now.AddDays(-policy.RetentionDays).ToUnixTimeSeconds();
        var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
        return database.Set<LocalIdentitySession>()
            .Where(row => EF.Functions.Collate(row.Id, ordinal).StartsWith(OrdinarySessionPolicy.Prefix) &&
                (row.ExpiresAt <= cutoff || (row.Revoked && row.EndedAt <= cutoff)))
            .OrderBy(row => row.ExpiresAt).ThenBy(row => row.Id).Take(BatchSize).ExecuteDeleteAsync(token);
    }
}
