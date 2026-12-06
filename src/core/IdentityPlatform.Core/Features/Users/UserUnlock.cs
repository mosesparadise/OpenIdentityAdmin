using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Confirms removal of one reviewed native sign-in lockout.</summary>
/// <example><code>var request = new UnlockUser(true);</code></example>
public sealed record UnlockUser([property: JsonRequired] bool Confirmed)
{
    public const string Permission = "users.unlock", Suffix = "/unlock";
}

/// <summary>Projects the native sign-in lock without disclosing counters or stored credentials.</summary>
/// <example><code>var status = new AccountLockout(id, "sample.user", true, true, expiry);</code></example>
public sealed record AccountLockout([property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string Id,
    [property: MinLength(1), MaxLength(UserDirectoryRules.UserNameLength)] string UserName, bool Enabled, bool Locked, DateTimeOffset ExpiresAt)
{
    /// <summary>Validates the bounded observation against the requested account.</summary>
    /// <example><code>bool valid = status.IsValid(requestedId);</code></example>
    public bool IsValid(string target) => Id == target && UserProfileRules.IsId(Id) &&
        UserDirectoryRules.IsValid(new(Id, UserName, Enabled)) && ExpiresAt.Offset == TimeSpan.Zero;
}
