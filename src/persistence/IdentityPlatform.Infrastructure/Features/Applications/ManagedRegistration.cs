using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.Infrastructure.Features.Applications;

/// <summary>Reads an exact current managed native registration under the same governance serialization used by editor writes.</summary>
internal sealed record ManagedRegistration(string ApplicationId, string ClientId, long Revision, long CredentialRevision, long? CredentialExpiresAt,
    long ObservedAt, string[] Redirects, string Profile = ApplicationEditorRules.Profile)
{
    internal System.Collections.Immutable.ImmutableArray<string> Origins { get; init; } = [];

    internal string? PostLogoutRedirectUri
    {
        get; init;
    }

    internal bool RequirePar
    {
        get; init;
    }

    internal bool Offline
    {
        get; init;
    }

    internal ConsentAuthority? Consent
    {
        get; init;
    }

    internal string? KeyFingerprint
    {
        get; init;
    }

    /// <summary>Upper bound for existing interaction and native token deadlines when a registration has an expiring credential.</summary>
    internal long ExpiresAt => CredentialExpiresAt ?? DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    /// <summary>Acquires governance before any managed policy or native registration read; no account or administrator capability is granted.</summary>
    internal static ValueTask LockAsync(ProtocolStorageScope scope, CancellationToken token) => scope.Owner.RunAsync(current =>
        new ValueTask(new CeremonyLocks((PlatformDbContext)scope.Owner.Database).AcquireAsync(new CeremonyLockPlan(true, false, [], []), current)), token, write: true);

    /// <summary>Reads managed issuer eligibility; each consuming operation independently verifies its bound requested policy.</summary>
    internal static async ValueTask<ManagedRegistration?> ReadAsync(ProtocolStorageScope scope, string clientId, CancellationToken token)
    {
        var current = await ManagedRegistrationState.ReadAsync(scope, clientId, token);
        return current?.Registration;
    }

    /// <summary>Persists the original registration watermark through the same current-state authority used by native reads.</summary>
    internal ValueTask<ManagedRegistration> ObserveAsync(ProtocolStorageScope scope, CancellationToken token) =>
        ManagedRegistrationState.ObserveAsync(scope, this, token);

    /// <summary>Checks immutable registration authority without record-array reference equality or logging native credentials.</summary>
    internal bool Matches(ManagedRegistration? current) => current is not null && ApplicationId == current.ApplicationId &&
        ClientId == current.ClientId && Revision == current.Revision && CredentialRevision == current.CredentialRevision &&
        PostLogoutRedirectUri == current.PostLogoutRedirectUri && RequirePar == current.RequirePar && Offline == current.Offline && Consent?.Fingerprint == current.Consent?.Fingerprint && Profile == current.Profile && KeyFingerprint == current.KeyFingerprint && CredentialExpiresAt == current.CredentialExpiresAt && current.ObservedAt >= ObservedAt && Redirects.SequenceEqual(current.Redirects, StringComparer.Ordinal) &&
        Origins.SequenceEqual(current.Origins, StringComparer.Ordinal);
}
