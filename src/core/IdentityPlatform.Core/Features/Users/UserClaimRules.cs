using System.Collections.Frozen;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Defines the finite type and value grammar for administrative account attributes.</summary>
/// <example><code>bool valid = UserClaimRules.IsType("department");</code></example>
public static class UserClaimRules
{
    public const int TypeLength = 32, ValueLength = 64, MaximumTypes = 16, MaximumValues = 16, MaximumAssignments = 128;
    private const string ProductPrefix = "identityplatform";

    private static readonly FrozenSet<string> Reserved = new[]
    {
        "sub", "iss", "aud", "exp", "iat", "nbf", "jti", "sid", "azp", "acr", "amr", "nonce", "act", "cnf", "scope", "scp",
        "subject", "issuer", "audience", "client-id", "auth-time", "token-use", "access-token", "refresh-token", "id-token",
        "name", "nameidentifier", "given-name", "family-name", "middle-name", "nickname", "preferred-username", "username",
        "profile", "picture", "website", "email", "email-verified", "emailverified", "gender", "birthdate", "zoneinfo", "locale",
        "phone", "phone-number", "phone-number-verified", "address", "updated-at", "role", "roles", "permission", "permissions",
        "admin", "administrator", "security-stamp", "authentication-method", "authentication-methods"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Accepts lowercase ASCII keys and rejects identifiers owned by Identity, protocol and governance authorities.</summary>
    /// <example><code>bool valid = UserClaimRules.IsType("department");</code></example>
    public static bool IsType(string? value) => value is { Length: > 0 and <= TypeLength } && char.IsAsciiLetterLower(value[0]) &&
        value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-') && !Reserved.Contains(value) &&
        !value.StartsWith(ProductPrefix, StringComparison.Ordinal);

    /// <summary>Requires nonempty display text without controls, malformed UTF-16 or padding.</summary>
    /// <example><code>bool valid = UserClaimRules.IsValue("Support");</code></example>
    public static bool IsValue(string? value) => ApplicationEditorRules.IsText(value, ValueLength) && value.AsSpan().Trim().SequenceEqual(value.AsSpan());

    /// <summary>Validates complete, sorted options and rejects ambiguous case variants within a field.</summary>
    /// <example><code>bool valid = UserClaimRules.IsCatalogue(view.Options);</code></example>
    public static bool IsCatalogue(IReadOnlyList<ClaimOption>? options) => options is { Count: <= MaximumTypes } &&
        options.All(option => option is not null && IsType(option.Type) && option.Values is { Count: > 0 and <= MaximumValues } &&
            option.Values.All(IsValue) && option.Values.Distinct(StringComparer.OrdinalIgnoreCase).Count() == option.Values.Count &&
            option.Values.SequenceEqual(option.Values.Order(StringComparer.Ordinal))) &&
        options.Select(option => option.Type).SequenceEqual(options.Select(option => option.Type).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

    /// <summary>Tests an exact logical type/value pair against the approved choices.</summary>
    /// <example><code>bool allowed = UserClaimRules.Allows(view.Options, selection);</code></example>
    public static bool Allows(IReadOnlyList<ClaimOption> options, AssignUserClaim selection) =>
        options.Any(option => option.Type == selection.Type && option.Values.Contains(selection.Value, StringComparer.Ordinal));

    /// <summary>Orders assignments with the same case-sensitive comparer on every provider and host.</summary>
    /// <example><code>var ordered = UserClaimRules.Order(view.Assignments);</code></example>
    public static IOrderedEnumerable<AssignUserClaim> Order(IEnumerable<AssignUserClaim> items) =>
        items.OrderBy(item => item.Type, StringComparer.Ordinal).ThenBy(item => item.Value, StringComparer.Ordinal);
}
