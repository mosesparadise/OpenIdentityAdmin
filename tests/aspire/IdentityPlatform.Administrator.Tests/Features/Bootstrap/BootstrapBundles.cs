using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using static IdentityPlatform.Administrator.Tests.Features.Bootstrap.BootstrapEvidence;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Independent approved bootstrap role and permission expectations.</summary>
internal static class BootstrapBundles
{
    private const string ApplicationAdministrator = "ApplicationAdministrator";
    private const string ApplicationPermissions = "applications.read applications.write applications.credentials applications.disable scopes.read scopes.write audiences.read audiences.write configuration.read configuration.evaluate";
    private const string IdentityAdministrator = "IdentityAdministrator";
    private const string IdentityPermissions = "users.read users.write users.disable users.unlock users.recovery roles.read roles.write roles.permissions grants.read grants.revoke sessions.read sessions.revoke";
    private const string Auditor = "Auditor";
    private const string AuditorPermissions = "applications.read scopes.read audiences.read users.read roles.read grants.read sessions.read audit.read configuration.read keys.read";
    internal const string PlatformAdministrator = "PlatformAdministrator";
    private const string AssignAdministrators = "administrators.assign", DeleteUsers = "users.delete", Preapprove = "applications.preapprove", Offline = "applications.offline";
    internal const string PermissionClaimType = "identityplatform.permission";

    /// <summary>Returns the independently pinned v1 catalogue, including the original platform union.</summary>
    internal static Dictionary<string, string> VersionOne()
    {
        var bundles = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ApplicationAdministrator] = ApplicationPermissions,
            [IdentityAdministrator] = IdentityPermissions,
            [Auditor] = AuditorPermissions
        };
        bundles[PlatformAdministrator] = string.Join(' ', bundles.Values.SelectMany(value => value.Split(' ')).Append(AssignAdministrators).Distinct(StringComparer.Ordinal));
        return bundles;
    }

    /// <summary>Checks the independently specified role, claim and administrator-binding contract.</summary>
    internal static async Task AssertBundlesAsync(PlatformDbContext database, string userId)
    {
        var platformId = await RequireCurrentCatalogueAsync(database);
        var binding = await database.UserRoles.SingleAsync(value => value.UserId == userId, Token);
        Assert.Equal(platformId, binding.RoleId);
    }

    /// <summary>Verifies each v4 role and every exact permission claim, including before the account and its membership are created.</summary>
    internal static async Task<string> RequireCurrentCatalogueAsync(PlatformDbContext database)
    {
        var expected = VersionOne();
        expected[PlatformAdministrator] += ' ' + DeleteUsers + ' ' + Preapprove + ' ' + Offline;
        var roles = await database.Roles.ToListAsync(Token);
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), roles.Select(value => value.Name!).Order(StringComparer.Ordinal));
        foreach (var role in roles)
        {
            var claims = await database.RoleClaims.Where(value => value.RoleId == role.Id).ToListAsync(Token);
            Assert.All(claims, claim => Assert.Equal(PermissionClaimType, claim.ClaimType));
            Assert.Equal(expected[role.Name!].Split(' ').Order(StringComparer.Ordinal), claims.Select(value => value.ClaimValue!).Order(StringComparer.Ordinal));
        }
        return roles.Single(value => value.Name == PlatformAdministrator).Id;
    }
}
