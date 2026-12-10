using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reads ordinary and administrator Identity rows using the caller's current persisted user-directory grant.</summary>
internal static class UserDirectoryReader
{
    private const int Lookahead = 1;

    /// <summary>Runs the username projection under current user-directory authority.</summary>
    internal static Task<UserPage> ReadAsync(IServiceScopeFactory factory, ApiIdentity identity, ApplicationListQuery query,
        ApiResourceProfile profile, TimeProvider clock, CancellationToken token) =>
        ApiDirectoryRead.ReadAsync(factory, identity, query, profile, clock, ApiReadResource.Users, PageAsync, token);

    /// <summary>Uses the native normalized username for prefix and ordering, with an ordinal subject tie-break and bounded field projections.</summary>
    private static async Task<UserPage> PageAsync(PlatformDbContext database, ILookupNormalizer normalizer, ApplicationListQuery query,
        DateTimeOffset expiry, CancellationToken token)
    {
        var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var source = ClosedAccountSubject.LiveUsers(database).AsNoTracking();
        if (query.Search.Length != 0)
        {
            var prefix = normalizer.NormalizeName(query.Search);
            if (string.IsNullOrEmpty(prefix))
            {
                throw new InvalidDataException();
            }
            source = source.Where(user => EF.Functions.Collate(user.NormalizedUserName!, ordinal).StartsWith(prefix));
        }
        var rows = await source.OrderBy(user => EF.Functions.Collate(user.NormalizedUserName!, ordinal))
            .ThenBy(user => EF.Functions.Collate(user.Id, ordinal)).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize + Lookahead)
            .Select(user => new
            {
                Item = new UserSummary(user.Id.Substring(0, UserDirectoryRules.IdLength + Lookahead),
                    user.UserName!.Substring(0, UserDirectoryRules.UserNameLength + Lookahead), user.IsEnabled),
                Normalized = user.NormalizedUserName!.Substring(0, UserDirectoryRules.UserNameLength + Lookahead)
            }).ToArrayAsync(token);
        if (rows.Any(row => !UserDirectoryRules.IsValid(row.Item) ||
            !string.Equals(normalizer.NormalizeName(row.Item.UserName), row.Normalized, StringComparison.Ordinal)))
        {
            throw new InvalidDataException();
        }
        return new(rows.Take(query.PageSize).Select(row => row.Item).ToArray(), query.Page, query.PageSize, rows.Length > query.PageSize, expiry);
    }
}
