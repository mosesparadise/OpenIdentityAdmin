using IdentityPlatform.Core.Features.ConfigurationHealth;
using System.Globalization;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Lifetimes = OpenIddict.Abstractions.OpenIddictConstants.Settings.TokenLifetimes;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Compare explicit OpenIddict settings with issuer ceilings without relaxing the stricter managed descriptor checks.</summary>
internal static class LifetimeCheck
{
    internal const string Excessive = DashboardRules.Excessive, Invalid = DashboardRules.Invalid;
    private const string Prefix = "tkn_lft:", Format = "c";
    private const int Depth = 2;
    private static readonly Dictionary<string, long> Limits = new(StringComparer.Ordinal)
    {
        [Lifetimes.AuthorizationCode] = AdministratorRegistrationPolicy.ProofLifetimeSeconds,
        [Lifetimes.AccessToken] = AdministratorRegistrationPolicy.TokenLifetimeSeconds,
        [Lifetimes.IdentityToken] = AdministratorRegistrationPolicy.TokenLifetimeSeconds,
        [Lifetimes.RequestToken] = ManagedLoginRules.LifetimeSeconds,
        [Lifetimes.DeviceCode] = DevicePollingWindow.LifetimeSeconds,
        [Lifetimes.UserCode] = DevicePollingWindow.LifetimeSeconds,
        [Lifetimes.RefreshToken] = OfflineSession.Duration
    };

    /// <summary>Absence inherits the issuer policy. Ambiguous or unsupported durations take precedence over excessive overrides.</summary>
    internal static string? Finding(string? settings)
    {
        if (settings is null)
        {
            return null;
        }
        if (settings.Length > RegistrationCheck.MetadataLimit)
        {
            throw new InvalidDataException();
        }
        using var document = JsonDocument.Parse(settings, new JsonDocumentOptions { MaxDepth = Depth });
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var excessive = false;
        foreach (var entry in document.RootElement.EnumerateObject())
        {
            if (!entry.Name.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!seen.Add(entry.Name) || !Limits.TryGetValue(entry.Name, out var seconds) ||
                entry.Value.ValueKind != JsonValueKind.String ||
                !TimeSpan.TryParseExact(entry.Value.GetString(), Format, CultureInfo.InvariantCulture, out var duration) ||
                duration <= TimeSpan.Zero)
            {
                return Invalid;
            }
            excessive |= duration > TimeSpan.FromSeconds(seconds);
        }
        return excessive ? Excessive : null;
    }
}
