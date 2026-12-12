using System.ComponentModel.DataAnnotations;
using System.Net.Mail;
using System.Text.Json.Serialization;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Identity.Governance;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Supplies the complete editable account profile. An explicit null clears the email.</summary>
/// <example><code>var input = new UserProfileInput("sample.user", null);</code></example>
public sealed record UserProfileInput(
    [property: JsonRequired, MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName,
    [property: JsonRequired, MaxLength(UserProfileRules.EmailLength)] string? Email);

/// <summary>Returns the account identity and current profile with the original editor authority deadline.</summary>
/// <example><code>var details = new UserProfileDetails(id, "sample.user", null, true, expiry);</code></example>
public sealed record UserProfileDetails(
    [property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName,
    [property: MaxLength(UserProfileRules.EmailLength)] string? Email, bool Enabled, DateTimeOffset ExpiresAt);

/// <summary>Defines the editable native identifiers and the finite representations shared by both HTTP boundaries.</summary>
/// <example><code>bool valid = UserProfileRules.IsValid(new UserProfileInput("sample.user", null));</code></example>
public static class UserProfileRules
{
    public const string Permission = "users.write";
    public const int EmailLength = 256;
    public const int MaximumRequestBytes = ApplicationEditorRules.MaximumRequestBytes;
    private const string Current = ".";
    private const string Parent = "..";

    /// <summary>Accepts native opaque IDs that can identify a single canonical HTTP path segment.</summary>
    /// <example><code>bool valid = UserProfileRules.IsId("legacy-subject");</code></example>
    public static bool IsId(string? value) => GovernanceRequest.IsIdentifier(value) && ApplicationEditorRules.IsText(value, UserDirectoryRules.IdLength) &&
        value is not (Current or Parent) && !value!.Contains('/') && !value.Contains('\\');

    /// <summary>Uses the native default username alphabet and permits an optional single, exact mailbox address.</summary>
    /// <example><code>bool valid = UserProfileRules.IsValid(input);</code></example>
    public static bool IsValid(UserProfileInput? input) => input?.UserName is { Length: > 0 and <= UserDirectoryRules.UserNameLength } name &&
        name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_' or '@' or '+') && IsEmail(input.Email);

    /// <summary>Accepts displayable native usernames including older spellings so administrators can correct them.</summary>
    /// <example><code>bool valid = UserProfileRules.IsValid(details);</code></example>
    public static bool IsValid(UserProfileDetails? details) => details is not null && IsId(details.Id) &&
        UserDirectoryRules.IsValid(new(details.Id, details.UserName, details.Enabled)) && IsEmail(details.Email);

    /// <summary>Excludes display names, lists, normalization aliases and control characters from a supplied mailbox.</summary>
    /// <example><code>bool valid = UserProfileRules.IsEmail("owner@example.test");</code></example>
    public static bool IsEmail(string? value) => value is null || ApplicationEditorRules.IsText(value, EmailLength) &&
        !value.Any(char.IsWhiteSpace) && MailAddress.TryCreate(value, out var address) && address.Address == value;
}
