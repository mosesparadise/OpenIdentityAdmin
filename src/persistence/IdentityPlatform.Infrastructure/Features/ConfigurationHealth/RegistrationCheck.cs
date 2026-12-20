using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Applications;
using OpenIddict.Abstractions;
using static IdentityPlatform.Core.Features.Applications.ApplicationEditorRules;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Only native metadata needed by the five checks. Never select hashes, keys, application properties or client names.</summary>
internal sealed record RegistrationMetadata(string Id, string? ClientId, string? Redirects, string? Returns, string? Requirements,
    string? Permissions, string? Settings);

/// <summary>Evaluate independent findings even when a registration no longer matches its approved editing profile.</summary>
internal sealed class RegistrationCheck
{
    internal const string RedirectRule = DashboardRules.Redirect, PkceRule = DashboardRules.Pkce, ScopeRule = DashboardRules.Scope;
    internal const string ExpiryRule = DashboardRules.Expiry;
    internal const int CallbackLimit = 131072, MetadataLimit = 4096;
    private const string ScopePrefix = OpenIddictConstants.Permissions.Prefixes.Scope;
    private const string ResponsePrefix = OpenIddictConstants.Permissions.Prefixes.ResponseType;
    private readonly List<string> findings = [];
    private readonly bool machine;
    internal string[] Scopes
    {
        get;
    }

    /// <summary>Read the managed profile independently of grant drift. Public device and machine grants need no code challenge.</summary>
    internal RegistrationCheck(ApplicationPolicy policy, RegistrationMetadata row, long now)
    {
        if (string.IsNullOrWhiteSpace(row.ClientId) || SystemApplication.Reserved(row.ClientId) ||
            policy.ApplicationId != row.Id || policy.Retired || policy.ObservedAt < 0 || now < 0 ||
            policy.Profile is not (Profile or WebKeyProfile or NativeProfile or BrowserProfile or DeviceProfile or
                MachineClientRules.Profile or MachineClientRules.KeyProfile))
        {
            throw new InvalidDataException();
        }
        machine = policy.Profile is MachineClientRules.Profile or MachineClientRules.KeyProfile;
        var code = !machine && policy.Profile != DeviceProfile;
        var permissions = Strings(row.Permissions, MetadataLimit);
        var requirements = Strings(row.Requirements, MetadataLimit);
        var advertisesCode = permissions.Contains(OpenIddictConstants.Permissions.GrantTypes.AuthorizationCode) ||
            permissions.Any(item => item.StartsWith(ResponsePrefix, StringComparison.Ordinal) &&
                item[ResponsePrefix.Length..].Split(' ').Contains(OpenIddictConstants.ResponseTypes.Code));
        if (!SafeCallbacks(row, policy.Profile, code, permissions))
        {
            findings.Add(RedirectRule);
        }
        if ((code || advertisesCode) && !requirements.Contains(OpenIddictConstants.Requirements.Features.ProofKeyForCodeExchange))
        {
            findings.Add(PkceRule);
        }
        if (Expired(policy, now))
        {
            findings.Add(ExpiryRule);
        }
        if (LifetimeCheck.Finding(row.Settings) is { } lifetime)
        {
            findings.Add(lifetime);
        }
        Scopes = Assignments(permissions);
    }

    /// <summary>One result per failed rule, including when several names depend on the same disabled resource.</summary>
    internal string[] Evaluate(IReadOnlyDictionary<string, string> eligible)
    {
        if (!Scopes.All(name => eligible.TryGetValue(name, out var kind) && (!machine || kind == CatalogueRules.Api)))
        {
            return [.. findings, ScopeRule];
        }
        return findings.ToArray();
    }

    /// <summary>Only valid finite assignments reach SQL. Reject prefix aliases, reserved names and duplicate permissions.</summary>
    private string[] Assignments(string[] permissions)
    {
        var assigned = permissions.Where(item => item.StartsWith(ScopePrefix, StringComparison.OrdinalIgnoreCase)).ToArray();
        var names = assigned.Select(item => item[ScopePrefix.Length..]).ToArray();
        if (assigned.Any(item => !item.StartsWith(ScopePrefix, StringComparison.Ordinal)) || !CatalogueRules.IsAssignment(names))
        {
            findings.Add(ScopeRule);
            return [];
        }
        return names;
    }

    /// <summary>Apply the native DNS policy and only permit the single distinct web-secret logout return with its endpoint.</summary>
    private static bool SafeCallbacks(RegistrationMetadata row, string profile, bool code, string[] permissions)
    {
        var redirects = Strings(row.Redirects, CallbackLimit);
        var returns = Strings(row.Returns, CallbackLimit);
        var logout = permissions.Contains(OpenIddictConstants.Permissions.Endpoints.EndSession);
        if (!code)
        {
            return redirects.Length == 0 && returns.Length == 0 && !logout;
        }
        if (redirects.Length is < 1 or > MaximumRedirects || redirects.Distinct(StringComparer.Ordinal).Count() != redirects.Length ||
            !redirects.All(value => profile == NativeProfile ? IsNativeRedirect(value) : IsRedirect(value)))
        {
            return false;
        }
        return logout ? profile == Profile && returns.Length == 1 && IsLogoutReturn(returns[0], redirects) : returns.Length == 0;
    }

    /// <summary>Compare both key and secret policy with the later of observed and sampled UTC. A missing required timestamp is unreadable.</summary>
    private static bool Expired(ApplicationPolicy policy, long now)
    {
        if (policy.Profile is NativeProfile or BrowserProfile or DeviceProfile)
        {
            return false;
        }
        var expiry = policy.CredentialExpiresAt ?? throw new InvalidDataException();
        if (expiry > DateTimeOffset.MaxValue.ToUnixTimeSeconds() || expiry < 0)
        {
            throw new InvalidDataException();
        }
        return expiry <= Math.Max(now, policy.ObservedAt);
    }

    /// <summary>Reject truncated projections or structurally unreadable arrays before emitting any page.</summary>
    private static string[] Strings(string? json, int maximum)
    {
        if (json is null)
        {
            return [];
        }
        if (json.Length > maximum || JsonSerializer.Deserialize<string[]>(json, ApplicationJson.Options) is not { } values ||
            values.Any(value => value is null))
        {
            throw new InvalidDataException();
        }
        return values;
    }
}
