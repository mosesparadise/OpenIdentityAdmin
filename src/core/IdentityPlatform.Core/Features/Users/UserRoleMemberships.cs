using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Identifies an existing custom Identity role to add to an ordinary user.</summary>
/// <example><code>var request = new RoleAssignment("reports-role");</code></example>
public sealed record RoleAssignment([property: MinLength(1), MaxLength(RoleDirectoryRules.IdLength)] string RoleId)
{
    /// <summary>Checks the exact bounded role identifier supplied in the request body.</summary>
    /// <example><code>bool valid = new RoleAssignment("reports-role").IsValid();</code></example>
    public bool IsValid() => GovernanceRequest.IsIdentifier(RoleId) && ApplicationEditorRules.IsText(RoleId, RoleDirectoryRules.IdLength);
}

/// <summary>Displays one assigned custom role in an eligible user's membership editor.</summary>
/// <example><code>var role = new AssignedRole("reports-role", "Reports");</code></example>
public sealed record AssignedRole([property: MinLength(1), MaxLength(RoleDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(RoleDirectoryRules.NameLength)] string Name);

/// <summary>Contains the complete bounded set of custom roles already assigned to the selected account.</summary>
/// <example><code>var view = new UserRoleMemberships("user-id", [], expiresAt);</code></example>
public sealed record UserRoleMemberships([property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string UserId,
    [property: MaxLength(UserRoleMemberships.Maximum)] IReadOnlyList<AssignedRole> Roles, DateTimeOffset ExpiresAt)
{
    public const int Maximum = 64;
    public const string Suffix = "/roles";
    public const string RemovalSuffix = "/removals";

    /// <summary>Checks the original target, exact role records, cardinality and canonical ordering before publication.</summary>
    /// <example><code>bool valid = view.IsValid("user-id");</code></example>
    public bool IsValid(string target) => UserProfileRules.IsId(target) && UserId == target && Roles is { Count: <= Maximum } &&
        Roles.All(role => role is not null && RoleDirectoryRules.IsValid(new RoleSummary(role.Id, role.Name, false))) &&
        Roles.Select(role => role.Id).SequenceEqual(Roles.Select(role => role.Id).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
}
