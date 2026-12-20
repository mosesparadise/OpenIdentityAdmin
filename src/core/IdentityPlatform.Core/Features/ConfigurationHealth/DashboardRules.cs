namespace IdentityPlatform.Core.Features.ConfigurationHealth;

/// <summary>Canonical public identifiers and the complete version-one vocabulary shared by producers and consumers.</summary>
internal static class DashboardRules
{
    internal const string Read = "configuration.read", Evaluate = "configuration.evaluate";
    internal const string Route = "/configuration-health", ApiPath = "/api/v1" + Route, BrowserPath = "/bff" + ApiPath;
    internal const string Redirect = "UnsafeRedirect", Pkce = "MissingPkce", Scope = "InvalidScopeReference";
    internal const string Expiry = "ExpiredCredential", Excessive = "ExcessiveTokenLifetime", Invalid = "InvalidTokenLifetime";
    internal const int Version = 1, MaximumIssues = 5;
    private const string Format = "D";

    /// <summary>Require a nonempty canonical management identifier without trimming or case folding.</summary>
    internal static bool Identifier(string? value) =>
        Guid.TryParseExact(value, Format, out var key) && key != Guid.Empty && value == key.ToString();

    /// <summary>Collapse the two lifetime observations into one stable rule for history, deduplication and filtering.</summary>
    internal static string? Rule(string? reason) => reason switch
    {
        Redirect or Pkce or Scope or Expiry => reason,
        Excessive or Invalid => Excessive,
        _ => null
    };
}
