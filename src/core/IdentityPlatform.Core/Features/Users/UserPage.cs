using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;
using IdentityPlatform.Core.Features.Identity.Governance;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Identifies a directory entry by its opaque Identity subject and displays its current username and enabled flag.</summary>
/// <example><code>var user = new UserSummary("sample-subject", "example-user", true);</code></example>
public sealed record UserSummary(
    [property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName,
    bool Enabled);

/// <summary>Returns a bounded directory observation with one-row lookahead and an absolute authority deadline.</summary>
/// <example><code>var page = new UserPage([user], 1, 25, false, originalExpiry);</code></example>
public sealed record UserPage(
    [property: MaxLength(ApplicationListQuery.MaximumSize)] IReadOnlyList<UserSummary> Items,
    [property: Range(1, ApplicationListQuery.MaximumPage)] int Page,
    [property: Range(1, ApplicationListQuery.MaximumSize)] int PageSize,
    bool HasMore, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Defines the fixed read surface and finite native projection shared by the API and browser proxy.</summary>
/// <example><code>bool display = UserDirectoryRules.IsValid(new UserSummary("sample-subject", "example-user", true));</code></example>
public static class UserDirectoryRules
{
    public const string Collection = "/users";
    public const string ApiPath = "/api/v1" + Collection;
    public const string BrowserPath = "/bff/api/v1" + Collection;
    public const string Permission = "users.read";
    public const int IdLength = 450;
    public const int UserNameLength = 256;

    /// <summary>Requires a bounded opaque subject and a complete displayable Identity username.</summary>
    /// <example><code>bool valid = UserDirectoryRules.IsValid(summary);</code></example>
    public static bool IsValid(UserSummary? value) => value is not null && GovernanceRequest.IsIdentifier(value.Id) &&
        ApplicationEditorRules.IsText(value.Id, IdLength) && ApplicationEditorRules.IsText(value.UserName, UserNameLength) &&
        value.UserName.AsSpan().Trim().SequenceEqual(value.UserName.AsSpan());
}
