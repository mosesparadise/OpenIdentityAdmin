using System.Globalization;
using IdentityPlatform.Core.Features.Users;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Reads exact logical claim choices from the management service's current deployment configuration.</summary>
internal static class ClaimCatalogue
{
    internal const string NativePrefix = "identityplatform.user.";
    private const string Section = "UserClaims:Catalogue";

    /// <summary>Rejects partial reloads, scalar aliases, sparse arrays and ambiguous values without echoing configuration.</summary>
    internal static IReadOnlyList<ClaimOption> Read(IConfiguration configuration)
    {
        var generation = configuration.GetReloadToken();
        var section = configuration.GetSection(Section);
        var fields = section.GetChildren().Take(UserClaimRules.MaximumTypes + 1).ToArray();
        if (section.Value is not null || fields.Length > UserClaimRules.MaximumTypes)
        {
            throw new InvalidDataException();
        }
        var options = fields.Select(ReadOption).OrderBy(option => option.Type, StringComparer.Ordinal).ToArray();
        if (generation.HasChanged || !UserClaimRules.IsCatalogue(options))
        {
            throw new InvalidDataException();
        }
        return options;
    }

    /// <summary>Rechecks the entire selection authority against the current generation immediately before publication or commit.</summary>
    internal static void RequireCurrent(IConfiguration configuration, IReadOnlyList<ClaimOption> reviewed)
    {
        var current = Read(configuration);
        if (current.Count != reviewed.Count || !current.Zip(reviewed).All(pair =>
            pair.First.Type == pair.Second.Type && pair.First.Values.SequenceEqual(pair.Second.Values, StringComparer.Ordinal)))
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
    }

    /// <summary>Requires a configured type to contain only consecutive array entries with scalar values.</summary>
    private static ClaimOption ReadOption(IConfigurationSection field)
    {
        var entries = field.GetChildren().Take(UserClaimRules.MaximumValues + 1).ToArray();
        if (field.Value is not null || !UserClaimRules.IsType(field.Key) || entries.Length is 0 or > UserClaimRules.MaximumValues)
        {
            throw new InvalidDataException();
        }
        var values = new string[entries.Length];
        for (var index = 0; index < entries.Length; index++)
        {
            var entry = entries[index];
            if (entry.Key != index.ToString(CultureInfo.InvariantCulture) || entry.GetChildren().Any() || !UserClaimRules.IsValue(entry.Value))
            {
                throw new InvalidDataException();
            }
            values[index] = entry.Value!;
        }
        Array.Sort(values, StringComparer.Ordinal);
        return new(field.Key, values);
    }
}
