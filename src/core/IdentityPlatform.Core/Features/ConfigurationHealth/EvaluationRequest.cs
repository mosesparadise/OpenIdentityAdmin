using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.ConfigurationHealth;

/// <summary>One canonical application and its exact observed schedule revision. An empty revision represents no job.</summary>
internal sealed record EvaluationRequest(string ApplicationId, Guid Revision)
{
    internal const string Route = DashboardRules.Route + "/{id}/evaluations", Suffix = "/evaluations";
    private const string Format = "D";
    private const int Prefix = 2, Punctuation = 3;

    /// <summary>Construct the exact versioned resource from an already validated identifier.</summary>
    internal static string Path(string id, bool browser) => (browser ? DashboardRules.BrowserPath : DashboardRules.ApiPath) + '/' + id + Suffix;

    /// <summary>Bind even the initial, empty schedule observation to the selected application.</summary>
    internal string Version => $"\x22{ApplicationId}.{Revision:D}\x22";

    /// <summary>Reject weak, list, wildcard, cross-target and noncanonical preconditions.</summary>
    internal static EvaluationRequest? Parse(string id, string? tag)
    {
        if (!DashboardRules.Identifier(id) || tag is null || tag.Length <= id.Length + Punctuation ||
            !Guid.TryParseExact(tag.AsSpan(id.Length + Prefix, tag.Length - id.Length - Punctuation), Format, out var revision))
        {
            return null;
        }
        var command = new EvaluationRequest(id, revision);
        return command.Version == tag ? command : null;
    }

    /// <summary>Reject extra or duplicate JSON properties and require positive, explicit confirmation.</summary>
    internal static void RequireConfirmation(byte[] body)
    {
        if (!ApplicationJson.Parse<EvaluationConfirmation>(body).Confirmed)
        {
            throw new InvalidDataException();
        }
    }
}

/// <summary>Confirm one check of all fixed configuration rules on the named application.</summary>
/// <example><code>var body = new EvaluationConfirmation(true);</code></example>
public sealed record EvaluationConfirmation(bool Confirmed);

/// <summary>Acknowledge a committed evaluation. Read the latest evidence with a new authorized query.</summary>
/// <example><code>var target = receipt.ApplicationId;</code></example>
public sealed record EvaluationReceipt(string ApplicationId, DateTimeOffset ExpiresAt) : IDirectoryObservation;
