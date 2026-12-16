using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Core.Features.Applications;

/// <summary>Requests a preview or confirms the exact reviewed replacement of a sign-in policy and its entire account list.</summary>
/// <example><code>var preview = new ConsentChange("external", [accountId], version, "security", false, false, string.Empty);</code></example>
public sealed record ConsentChange(string Mode, [property: MaxLength(ConsentRules.AccountLimit)] string[] Subjects,
    string PolicyVersion, string Reason, bool InventoryVerified, bool Confirmed, string Review);

/// <summary>Returns safe, current registration details and the resolved account IDs for one short-lived review.</summary>
/// <example><code>var confirm = preview with { Confirmed = true, Review = result.Review }; // Preserve both original versions.</code></example>
public sealed record ConsentReview(ApplicationDetails Application, string[] AdditionalScopes, string Mode, string PolicyVersion,
    string[] Subjects, bool Current, string ProposedMode, string[] ResolvedSubjects, string Review, DateTimeOffset ExpiresAt);

/// <summary>Defines the sign-in and offline consent contract shared by both authenticated surfaces.</summary>
/// <example><code>if (!ConsentRules.Valid(input, commit: true)) return Results.BadRequest();</code></example>
public static class ConsentRules
{
    public const string Offline = "offline";
    public const string AccessSuffix = "/access-policy";
    public const string Suffix = "/consent-policy";
    public const string Explicit = "explicit", FirstParty = "first-party", External = "external";
    public const int AccountLimit = 16;
    private const int DigestLength = 64;

    /// <summary>Limits replacements to distinct, exact account identifiers and requires explicit inventory verification only for first-party decisions.</summary>
    /// <example><code>var valid = ConsentRules.Population("external", [localAccountId]);</code></example>
    public static bool Population(string mode, string[] subjects) => subjects is { Length: <= AccountLimit } &&
        (mode == External ? subjects.Length > 0 && subjects.All(UserProfileRules.IsId) &&
            subjects.Distinct(StringComparer.Ordinal).Count() == subjects.Length : mode is FirstParty or Explicit or Offline && subjects.Length == 0);

    /// <summary>Rejects ambiguous confirmations, fabricated reason vocabulary and requests with the wrong decision shape.</summary>
    /// <example><code>var previewAllowed = ConsentRules.Valid(input, commit: false);</code></example>
    public static bool Valid(ConsentChange input, bool commit) => Population(input.Mode, input.Subjects) &&
        ApplicationVersion.IsCanonical(input.PolicyVersion) && ApplicationLifecycleRules.Reason(new(input.Reason, true)) is not null &&
        input.InventoryVerified == (input.Mode == FirstParty) && input.Confirmed == commit &&
        (commit ? input.Review is { Length: DigestLength } && input.Review.All(char.IsAsciiHexDigitUpper) : input.Review == string.Empty);
}
