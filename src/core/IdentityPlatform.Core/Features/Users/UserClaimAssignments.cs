using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Identifies one logical administrative attribute and its exact allowed value.</summary>
/// <example><code>var selection = new AssignUserClaim("department", "Support");</code></example>
public sealed record AssignUserClaim(
    [property: JsonRequired, MinLength(1), MaxLength(UserClaimRules.TypeLength)] string Type,
    [property: JsonRequired, MinLength(1), MaxLength(UserClaimRules.ValueLength)] string Value)
{
    /// <summary>Checks the bounded input before the management service validates its current catalogue membership.</summary>
    /// <example><code>bool valid = selection.IsValid();</code></example>
    public bool IsValid() => UserClaimRules.IsType(Type) && UserClaimRules.IsValue(Value);
}

/// <summary>Lists the ordered, deployment-approved choices for one administrative attribute.</summary>
/// <example><code>var option = new ClaimOption("department", ["Operations", "Support"]);</code></example>
public sealed record ClaimOption(
    [property: MinLength(1), MaxLength(UserClaimRules.TypeLength)] string Type,
    [property: MinLength(1), MaxLength(UserClaimRules.MaximumValues)] IReadOnlyList<string> Values);

/// <summary>Returns the reviewed account, its available choices and assigned catalogue pairs with the authority deadline.</summary>
/// <example><code>var view = new UserClaimAssignments("user-id", "sample.user", [option], [selection], expires);</code></example>
public sealed record UserClaimAssignments([property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName,
    [property: MaxLength(UserClaimRules.MaximumTypes)] IReadOnlyList<ClaimOption> Options,
    [property: MaxLength(UserClaimRules.MaximumAssignments)] IReadOnlyList<AssignUserClaim> Assignments, DateTimeOffset DecisionExpiresAtUtc)
{
    public const string Suffix = "/claims";

    /// <summary>Requires the requested account, a canonical catalogue and a unique ordered subset of that catalogue.</summary>
    /// <example><code>bool valid = view.IsValid("user-id");</code></example>
    public bool IsValid(string target) => Id == target && UserProfileRules.IsId(Id) && UserDirectoryRules.IsValid(new(Id, UserName, true)) &&
        DecisionExpiresAtUtc.Offset == TimeSpan.Zero && UserClaimRules.IsCatalogue(Options) &&
        Assignments is { Count: <= UserClaimRules.MaximumAssignments } && Assignments.All(item => item is not null && UserClaimRules.Allows(Options, item)) &&
        Assignments.SequenceEqual(UserClaimRules.Order(Assignments.Distinct()));
}
