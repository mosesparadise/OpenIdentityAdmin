using System.Text.Json.Serialization;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Confirms that the administrator reviewed the account and requests recovery at its established destination.</summary>
/// <example><code>var request = new RequestUserRecovery(true);</code></example>
public sealed record RequestUserRecovery([property: JsonRequired] bool Confirmed)
{
    public const string EnabledSetting = "AccountRecovery:Enabled";
    public const string Permission = "users.recovery", Suffix = "/recovery-requests";
}
