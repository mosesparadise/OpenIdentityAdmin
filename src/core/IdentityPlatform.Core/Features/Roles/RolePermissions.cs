using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using IdentityPlatform.Core.Features.Identity.Governance;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Core.Features.Roles;

/// <summary>Lists every product choice and the exact grants currently persisted for one editable specialist role.</summary>
/// <example><code>bool complete = review.IsValid(selectedRoleId);</code></example>
public sealed record RolePermissionReview(
    [property: MinLength(1), MaxLength(RoleDirectoryRules.IdLength)] string RoleId,
    [property: MinLength(1), MaxLength(RoleDirectoryRules.NameLength)] string RoleName,
    [property: MaxLength(RolePermissionRules.MaximumPermissions)] IReadOnlyList<string> Allowed,
    [property: MaxLength(RolePermissionRules.MaximumPermissions)] IReadOnlyList<string> Granted, DateTimeOffset ExpiresAt)
{
    /// <summary>Requires the exact role, complete ordinal catalogue and unique ordinal subset of persisted grants.</summary>
    /// <example><code>bool usable = review.IsValid(requestedRoleId) &amp;&amp; review.ExpiresAt &gt; clock.GetUtcNow();</code></example>
    public bool IsValid(string target) => RolePermissionRules.IsId(target) && RoleId == target && RoleName is not null &&
        RolePermissionRules.IsSpecialist(RoleName) && AdministratorPermissions.Bundles.TryGetValue(RoleName, out var bundle) &&
        Allowed is { Count: <= RolePermissionRules.MaximumPermissions } && Allowed.SequenceEqual(bundle.Order(StringComparer.Ordinal)) &&
        Granted is { Count: <= RolePermissionRules.MaximumPermissions } && Granted.All(bundle.Contains) &&
        Granted.SequenceEqual(Granted.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
}

/// <summary>Requests one explicit addition or removal. The API binds it to the originally reviewed version.</summary>
/// <example><code>var removal = new RolePermissionChange("audit.read", false);</code></example>
public sealed record RolePermissionChange([property: JsonRequired, MinLength(1), MaxLength(RolePermissionRules.PermissionLength)] string Permission,
    [property: JsonRequired] bool Add)
{
    /// <summary>Accepts exact catalogue permission identifiers; target-specific eligibility is verified under the governance lock.</summary>
    /// <example><code>bool known = new RolePermissionChange("roles.read", true).IsValid();</code></example>
    public bool IsValid() => Permission is not null && AdministratorPermissions.Bundles[AdministratorPermissions.PlatformRole].Contains(Permission);
}

/// <summary>Identifies one admitted command until its original expiry. The issuer independently authenticates its owner.</summary>
/// <example><code>bool current = pending.IsValid() &amp;&amp; pending.ExpiresAt &gt; clock.GetUtcNow();</code></example>
public sealed record RolePermissionPending(
    [property: MinLength(RolePermissionRules.HandleLength), MaxLength(RolePermissionRules.HandleLength)] string Handle, DateTimeOffset ExpiresAt)
{
    /// <summary>Requires a canonical lower-hex handle and a positive UTC deadline.</summary>
    /// <example><code>bool valid = pending.IsValid();</code></example>
    public bool IsValid() => RolePermissionRules.IsHandle(Handle) &&
        ExpiresAt.Offset == TimeSpan.Zero && ExpiresAt > DateTimeOffset.UnixEpoch;
}

/// <summary>Defines the versioned specialist role resource and both required persisted governance permissions.</summary>
/// <example><code>var path = RoleDirectoryRules.ApiPath + "/" + Uri.EscapeDataString(roleId) + RolePermissionRules.Suffix;</code></example>
public static class RolePermissionRules
{
    public const string Suffix = "/permissions";
    public const string Route = RoleDirectoryRules.Collection + "/{id}" + Suffix;
    public const string Permission = GovernancePermissions.ChangeGrants;
    public const string AssignPermission = GovernancePermissions.AssignAdministrators;
    public const int HandleLength = 32;
    public const int PermissionLength = 64;
    public const int MaximumPermissions = 12;

    /// <summary>Restricts editing to the three specialist roles explicitly approved for the governance editor.</summary>
    /// <example><code>bool editable = RolePermissionRules.IsSpecialist("Auditor");</code></example>
    public static bool IsSpecialist(string? name) => name is AdministratorPermissions.ApplicationRole or AdministratorPermissions.IdentityRole or AdministratorPermissions.AuditorRole;

    /// <summary>Accepts exactly the 32 lowercase hexadecimal characters used by the immutable pending command locator.</summary>
    /// <example><code>bool canonical = RolePermissionRules.IsHandle(pending.Handle);</code></example>
    public static bool IsHandle(string? value) => value is { Length: HandleLength } && value.All(char.IsAsciiHexDigitLower);

    /// <summary>Accepts one bounded native Identity key that can appear in a canonical URL segment.</summary>
    /// <example><code>bool usable = RolePermissionRules.IsId("auditor-role-id");</code></example>
    public static bool IsId(string? value) => UserProfileRules.IsId(value);
}
