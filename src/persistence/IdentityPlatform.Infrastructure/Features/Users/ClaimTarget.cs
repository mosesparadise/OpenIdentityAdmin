using System.Text.Json;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Observes the exact managed attributes of an eligible account using the transaction's authoritative catalogue.</summary>
internal static class ClaimTarget
{
    private const string Domain = "user-claims-v1";
    private const string Delimiter = ":";

    /// <summary>Checks protected targets before projecting the native fields required to establish the observation.</summary>
    internal static async Task<ClaimView> ReadAsync(PlatformDbContext db, string actor, string id, DateTimeOffset expiry,
        IReadOnlyList<ClaimOption> options, CancellationToken token)
    {
        await UnlockTarget.RequireAsync(db, actor, id, token);
        var user = await db.Users.AsNoTracking().Where(row => row.Id == id).Select(row => new PlatformUser
        {
            Id = row.Id,
            UserName = row.UserName,
            ConcurrencyStamp = row.ConcurrencyStamp
        }).SingleOrDefaultAsync(token);
        return await ObserveAsync(db, user, id, expiry, options, token);
    }

    /// <summary>Binds one native account observation to the complete effective catalogue and its visible assignments.</summary>
    internal static async Task<ClaimView> ObserveAsync(PlatformDbContext db, PlatformUser? user, string id, DateTimeOffset expiry,
        IReadOnlyList<ClaimOption> options, CancellationToken token)
    {
        if (user is null || user.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var assignments = await AssignmentsAsync(db, id, options, token);
        var details = new UserClaimAssignments(id, user.UserName!, options, assignments, expiry);
        if (!details.IsValid(id) || string.IsNullOrEmpty(user.ConcurrencyStamp))
        {
            throw new InvalidDataException();
        }
        var version = UserProfileVersion.Create(Domain, JsonSerializer.Serialize(new
        {
            id,
            user.UserName,
            user.ConcurrencyStamp,
            options,
            assignments
        }));
        return new(details, version);
    }

    /// <summary>Filters exact allowed pairs in SQL. The trailing delimiter distinguishes padded values even under SQL Server binary collation.</summary>
    private static async Task<AssignUserClaim[]> AssignmentsAsync(PlatformDbContext db, string id, IReadOnlyList<ClaimOption> options, CancellationToken token)
    {
        if (options.Count == 0)
        {
            return [];
        }
        var found = await ManagedRows(db, id, options).ToArrayAsync(token);
        if (found.Length > UserClaimRules.MaximumAssignments || found.Any(row => row.UserId != id ||
            row.ClaimType is null || !row.ClaimType.StartsWith(ClaimCatalogue.NativePrefix, StringComparison.Ordinal)))
        {
            throw new InvalidDataException();
        }
        return UserClaimRules.Order(found.Select(row => new AssignUserClaim(row.ClaimType![ClaimCatalogue.NativePrefix.Length..], row.ClaimValue!))).ToArray();
    }

    /// <summary>Matches the independently delimited native type and complete pair so embedded delimiters in old claim types or values cannot create aliases.</summary>
    internal static IQueryable<IdentityUserClaim<string>> ManagedRows(PlatformDbContext db, string id, IReadOnlyList<ClaimOption> options)
    {
        var types = options.Select(option => ClaimCatalogue.NativePrefix + option.Type + Delimiter).ToArray();
        var pairs = options.SelectMany(option => option.Values.Select(value => ClaimCatalogue.NativePrefix + option.Type + Delimiter + value + Delimiter)).ToArray();
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        var rows = db.UserClaims.AsNoTracking().Where(row => row.UserId == id && row.ClaimType != null && row.ClaimValue != null)
            .Select(row => new { Row = row, Type = row.ClaimType + Delimiter, Pair = row.ClaimType + Delimiter + row.ClaimValue + Delimiter });
        var managed = collation is null ? rows.Where(row => types.Contains(row.Type) && pairs.Contains(row.Pair)) :
            rows.Where(row => types.Contains(EF.Functions.Collate(row.Type, collation)) && pairs.Contains(EF.Functions.Collate(row.Pair, collation)));
        return managed.OrderBy(row => row.Row.Id).Select(row => row.Row).Take(UserClaimRules.MaximumAssignments + 1);
    }
}

/// <summary>Pairs the public editor body with its strong account and catalogue validator.</summary>
internal sealed record ClaimView(UserClaimAssignments Details, string Version);

/// <summary>Binds the exact logical assignment to its original account and review.</summary>
internal sealed record ClaimIntent(string Id, AssignUserClaim Input, string Version);
