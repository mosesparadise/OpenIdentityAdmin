using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Projects the bounded, validated native Identity role catalogue inside the current read transaction.</summary>
internal static class RoleDirectoryReader
{
    /// <summary>Validates the native names before literal ordinal search, stable paging and one-row lookahead.</summary>
    internal static async Task<RolePage> PageAsync(PlatformDbContext database, ILookupNormalizer normalizer, ApplicationListQuery query,
        DateTimeOffset expiry, CancellationToken token)
    {
        var roles = await new GovernanceGrants(database).ReadRolesAsync(token);
        var prefix = normalizer.NormalizeName(query.Search) ?? throw new InvalidDataException();
        var rows = roles.Select(role => new
        {
            Item = new RoleSummary(role.Id, role.Name!, role.Name is not null && AdministratorPermissions.Bundles.ContainsKey(role.Name)),
            role.NormalizedName
        }).ToArray();
        if (rows.Any(row => !RoleDirectoryRules.IsValid(row.Item) || row.NormalizedName is null ||
            !string.Equals(normalizer.NormalizeName(row.Item.Name), row.NormalizedName, StringComparison.Ordinal)))
        {
            throw new InvalidDataException();
        }
        var matches = rows.Where(row => row.NormalizedName!.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(row => row.NormalizedName, StringComparer.Ordinal).ThenBy(row => row.Item.Id, StringComparer.Ordinal)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize + 1).ToArray();
        return new(matches.Take(query.PageSize).Select(row => row.Item).ToArray(), query.Page, query.PageSize, matches.Length > query.PageSize, expiry);
    }
}
