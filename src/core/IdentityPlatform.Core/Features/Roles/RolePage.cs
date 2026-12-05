using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Identity.Permissions;

namespace IdentityPlatform.Core.Features.Roles;

/// <summary>Displays an Identity role without its membership, permission claims or security metadata.</summary>
/// <example><code>var role = new RoleSummary("reports-role", "Reports", false);</code></example>
public sealed record RoleSummary(
    [property: MinLength(1), MaxLength(RoleDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(RoleDirectoryRules.NameLength)] string Name,
    bool Reserved);

/// <summary>Returns a bounded page of roles under the original observation deadline.</summary>
/// <example><code>var page = new RolePage([role], 1, 25, false, expiresAt);</code></example>
public sealed record RolePage(
    [property: MaxLength(ApplicationListQuery.MaximumSize)] IReadOnlyList<RoleSummary> Items,
    [property: Range(1, ApplicationListQuery.MaximumPage)] int Page,
    [property: Range(1, ApplicationListQuery.MaximumSize)] int PageSize,
    bool HasMore, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Defines the versioned role collection and its public projection.</summary>
/// <example><code>bool accepted = RoleDirectoryRules.IsValid(role);</code></example>
public static class RoleDirectoryRules
{
    public const string Collection = "/roles";
    public const string ApiPath = "/api/v1" + Collection;
    public const string BrowserPath = "/bff/api/v1" + Collection;
    public const string Permission = "roles.read";
    public const int IdLength = 450;
    public const int NameLength = 256;

    /// <summary>Requires bounded native identifiers, complete role names and an accurate reserved flag.</summary>
    /// <example><code>bool accepted = RoleDirectoryRules.IsValid(new RoleSummary("reports-role", "Reports", false));</code></example>
    public static bool IsValid(RoleSummary? role) => role is not null &&
        GovernanceRequest.IsIdentifier(role.Id) &&
        ApplicationEditorRules.IsText(role.Id, RoleDirectoryRules.IdLength) && ApplicationEditorRules.IsText(role.Name, NameLength) &&
        IsClassificationValid(role);

    /// <summary>Requires canonical spelling for each reserved name and distinguishes every other persisted role as custom.</summary>
    private static bool IsClassificationValid(RoleSummary role) => AdministratorPermissions.Bundles.ContainsKey(role.Name) ? role.Reserved :
        !role.Reserved && !AdministratorPermissions.Bundles.Keys.Contains(role.Name.Trim(), StringComparer.OrdinalIgnoreCase);
}
