using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Records the reviewed reason and explicit confirmation for one ordinary account.</summary>
/// <example><code>var request = new DisableUser("offboarding", true);</code></example>
public sealed record DisableUser([property: JsonRequired] string Reason, [property: JsonRequired] bool Confirmed)
{
    public const string Security = "security", Offboarding = "offboarding";
    public const string Permission = "users.disable", Suffix = "/disable";

    /// <summary>Accepts only a supported audit reason and an affirmative decision.</summary>
    /// <example><code>bool valid = request.IsValid();</code></example>
    public bool IsValid() => Confirmed && Reason is Security or Offboarding;
}

/// <summary>Returns the minimum account identity and status needed for a disablement decision.</summary>
/// <example><code>var view = new AccountStatus(id, "sample.user", true, expiry);</code></example>
public sealed record AccountStatus([property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName, bool Enabled, DateTimeOffset ExpiresAt)
{
    /// <summary>Validates the returned account and its bounded display fields against the requested target.</summary>
    /// <example><code>bool valid = view.IsValid(requestedId);</code></example>
    public bool IsValid(string target) => Id == target && UserProfileRules.IsId(Id) &&
        UserDirectoryRules.IsValid(new(Id, UserName, Enabled)) && ExpiresAt.Offset == TimeSpan.Zero;
}
