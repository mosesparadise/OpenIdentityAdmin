using System.Collections.Frozen;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.Audit;

/// <summary>Reports a redacted event with public object identifiers and derived correlation references only.</summary>
/// <example><code>var change = (entry.OccurredAt, entry.Action, entry.Outcome, entry.Correlation);</code></example>
public sealed record AuditEntry(DateTimeOffset OccurredAt, string Action, string Outcome, string ActorType, string? ActorId,
    string TargetType, string? TargetId, string Correlation, string? RelatedCorrelation);

/// <summary>Returns a descending audit window with an exclusive upper bound and a live authority deadline.</summary>
/// <example><code>var next = page.NextCursor; // Continue with the original filters while page.ExpiresAt is current.</code></example>
public sealed record AuditPage([property: MaxLength(ApplicationListQuery.MaximumSize)] IReadOnlyList<AuditEntry> Items,
    DateTimeOffset From, DateTimeOffset Until, int PageSize, string? NextCursor, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Limits both management surfaces to reviewed security vocabulary. New event kinds remain concealed until reviewed.</summary>
internal static class AuditRules
{
    internal const string ConfigurationEvaluated = "ApplicationConfigurationEvaluated";
    internal const string Permission = "audit.read", Route = "/audit-events";
    internal const string ApiPath = "/api/v1" + Route, BrowserPath = "/bff" + ApiPath;
    internal const string Withheld = "withheld";
    private const string Domain = "platform-audit-correlation-v1/";

    /// <summary>Preserve correlation across stores without publishing private recovery or registration selectors.</summary>
    internal static string Correlation(Guid id) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Domain + id)));

    private const string Canonical = "D";
    internal const int ReferenceLength = 64;
    internal static readonly string[] IdentifiedActors = ["User", "account", "application", "machine"];
    internal static readonly string[] IdentifiedTargets = ["User", "Role", "Application", "application", "Scope", "Audience",
        "administrator-account", "pilot-account", "SubjectGrantJob"];
    internal static readonly FrozenSet<string> Actors = IdentifiedActors.Concat(["anonymous", "Visitor", "protocol-client", "local-operator"]).ToFrozenSet(StringComparer.Ordinal);
    internal static readonly FrozenSet<string> Targets = IdentifiedTargets.Concat(["Registration", "authorization", "administrator-browser-login",
        "local-session-digest"]).ToFrozenSet(StringComparer.Ordinal);
    internal static readonly FrozenSet<string> Outcomes = new[] { "Accepted", "Denied", "Rejected", "accepted", "denied", "revoked",
        "session-created", "approved-for-native-processing", "verified-no-op", "created", "authority", "target", "storage", "clock" }.ToFrozenSet(StringComparer.Ordinal);
    internal static readonly FrozenSet<string> Actions = new[]
    {
        ConfigurationEvaluated, "ApplicationCreated", "ApplicationEdited", "ApplicationPublicKeyRegistered", "ApplicationPublicKeyReplaced", "ApplicationSecretReplaced",
        "ApplicationDisabled", "ApplicationEnabled", "ApplicationScopesAssigned", "ApplicationCloned", "ApplicationRetired",
        "ApplicationGrantRevocationAccepted", "ApplicationGrantRevocationContinued", "ApplicationGrantRevocationAdvanced",
        "ApplicationGrantRevocationSucceeded", "ApplicationGrantRevocationStopped", "ApplicationOfflineApproved", "ApplicationOfflineWithdrawn",
        "ApplicationConsentWithdrawn", "ApplicationFirstPartyDesignated", "ApplicationExternalPreapproved",
        "AudienceCreated", "AudienceEdited", "ScopeCreated", "ScopeEdited", "CatalogueDeletionAdmitted", "CatalogueDeleted", "CatalogueDeletionRejected",
        "AdministratorBundleAssigned", "AdministratorBundleRemoved", "AdministratorGrantAdded", "AdministratorGrantRemoved",
        "AdministratorEnabled", "AdministratorDisabled", "AdministratorSuspended", "AdministratorResumed",
        "administrator-password", "administrator-factor", "administrator-enrollment", "administrator-recovery", "administrator-replacement",
        "administrator-regeneration", "administrator-passkey-login", "administrator-passkey-added", "administrator-passkey-replaced",
        "administrator-passkey-removed", "administrator-logout", "administrator-browser-start", "administrator-browser-attach",
        "administrator-browser-complete", "administrator-browser-audit-link",
        "UserClaimAssigned", "UserDisabledForSecurity", "UserDisabledForOffboarding", "UserDeletionPaused", "UserDeletionAccepted",
        "UserDeletionResumed", "UserDeletionCompleted", "UserRoleAssigned", "AssignedToUser", "UserRoleRemoved", "RemovedFromUser",
        "UserUnlocked", "UserCreated", "UserProfileUpdated", "UserPasswordRecovered", "UserRecoveryAddressConfirmed",
        "UserRecoveryRequested", "UserRecoveryAddressConfirmationRequested", "RoleCreated", "RegistrationRequested",
        "RegistrationCompleted", "SelfServiceResetRequested", "OrdinarySessionStarted", "OrdinarySessionEnded",
        "OrdinaryAuthenticatorEnrolled", "OrdinaryAuthenticatorRecovered", "OrdinaryAuthenticatorReplaced", "OrdinaryRecoveryCodesRegenerated",
        "OrdinaryPasskeyAdded", "OrdinaryPasskeyRemoved", "OrdinaryPasskeyReplaced", "OrdinaryFederationLinked", "OrdinaryFederationRemoved",
        "pilot-initialization", "password-verification", "session-replacement", "authorization-decision",
        "managed-code-issued", "managed-token-issued", "machine-token-issued", "managed-session-ended",
        "managed-password", "managed-mfa", "managed-consent-remembered", "managed-consent-reused", "managed-first-party-sign-in",
        "managed-external-sign-in", "managed-preapproval-denied", "managed-preapproval-review", "managed-offline-approved",
        "managed-consent", "managed-access-client-revoked", "managed-offline-client-revoked", "managed-offline-withdrawn",
        "managed-offline-replayed", "managed-offline-renewed", "grant-withdrawn", "grant-revoked-account-request", "grant-revoked-security-review",
        "subject-revoke-account-request", "subject-resume-account-request", "subject-revoke-security-review", "subject-resume-security-review",
        "subject-grants-advanced", "subject-grants-revoked", "subject-grants-stopped"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Restrict displayed or searchable object identifiers to canonical platform GUIDs.</summary>
    internal static bool Identifier(string? value) => Guid.TryParseExact(value, Canonical, out var id) && id != Guid.Empty && value == id.ToString();

    /// <summary>Reject unrecognized data at the browser boundary even if an upstream response was compromised.</summary>
    internal static bool Public(AuditEntry item) =>
        (Actions.Contains(item.Action) || item.Action == Withheld) && (Outcomes.Contains(item.Outcome) || item.Outcome == Withheld) &&
        (Actors.Contains(item.ActorType) || item.ActorType == Withheld) && (Targets.Contains(item.TargetType) || item.TargetType == Withheld) &&
        (item.ActorId is null || IdentifiedActors.Contains(item.ActorType) && Identifier(item.ActorId)) &&
        (item.TargetId is null || IdentifiedTargets.Contains(item.TargetType) && Identifier(item.TargetId)) &&
        Reference(item.Correlation) && (item.RelatedCorrelation is null || Reference(item.RelatedCorrelation));

    /// <summary>Require exactly one SHA-256 reference in the wire representation.</summary>
    private static bool Reference(string? value) => value is { Length: ReferenceLength } && value.All(char.IsAsciiHexDigitUpper);
}
