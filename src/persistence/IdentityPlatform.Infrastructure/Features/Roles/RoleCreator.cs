using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Roles;

/// <summary>Creates and audits one empty native role while the caller holds the governance lock and original write lease.</summary>
internal static class RoleCreator
{
    private const string Role = "Role", Created = "RoleCreated";

    /// <summary>Checks the complete locked namespace and capacity before allowing native validation and persistence.</summary>
    internal static ValueTask<CreatedRole> StageAsync(ProtocolStorageScope scope, RoleCreation input, string actor,
        DateTimeOffset expiry, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var database = (PlatformDbContext)scope.Owner.Database;
        using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<GovernanceRoleManager>();
        manager.RequireOperation(database, current);
        var normalized = manager.NormalizeKey(input.Name);
        if (!input.IsValid() || string.IsNullOrWhiteSpace(normalized) || normalized.Length > RoleDirectoryRules.NameLength ||
            AdministratorPermissions.Bundles.Keys.Any(name => manager.NormalizeKey(name) == normalized))
        {
            throw new InvalidRoleName();
        }
        var roles = await new GovernanceGrants(database).ReadRolesAsync(current);
        if (roles.Count >= GovernanceLimits.Roles || roles.Any(row => row.NormalizedName?.Trim() == normalized))
        {
            throw new RoleCreationConflict();
        }
        var role = new IdentityRole(input.Name);
        var id = role.Id;
        var result = await manager.CreateAsync(role);
        if (!result.Succeeded)
        {
            var duplicate = manager.ErrorDescriber.DuplicateRoleName(input.Name).Code;
            if (result.Errors.Any(error => error.Code == duplicate))
            {
                throw new RoleCreationConflict();
            }
            throw new InvalidDataException();
        }
        await IdentityChangeAudit.SaveAsync(database, actor, id, Role, Created, Guid.NewGuid(), scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), current);
        var saved = await database.Roles.AsNoTracking().SingleAsync(row => row.Id == id, current);
        if (saved.Id != id || saved.Name != input.Name || saved.NormalizedName != normalized || string.IsNullOrEmpty(saved.ConcurrencyStamp) ||
            await database.UserRoles.AnyAsync(row => row.RoleId == id, current) || await database.RoleClaims.AnyAsync(row => row.RoleId == id, current))
        {
            throw new InvalidDataException();
        }
        return new CreatedRole(id, input.Name, expiry);
    }, token, write: true);
}

/// <summary>Indicates that the current namespace or bounded role catalogue cannot accept the requested name.</summary>
internal sealed class RoleCreationConflict : Exception;

/// <summary>Indicates that the native normalized name cannot represent a new custom role.</summary>
internal sealed class InvalidRoleName : Exception;
