using System.Globalization;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;

namespace IdentityPlatform.Admin.Bff.Features.BrowserSessions;

/// <summary>Captures a trusted asynchronous durable read for synchronous native antiforgery; never binds directly from submitted generation data.</summary>
internal sealed class BrowserRequestBinding
{
    private const string Separator = ":";
    private const string Purpose = "browser-mutation-v1";
    private const string GrantPurpose = "grant-withdrawal-v1";
    private const string RolePurpose = "role-mutation-v1";
    private const string RolePermissionPurpose = "role-permission-preparation-v1";
    private const string UserClaimPurpose = "user-claim-assignment-v1";
    private const string UserDeletionPurpose = "user-deletion-v1";
    private const string UserPurpose = "user-mutation-v1";
    private const string CataloguePurpose = "catalogue-mutation-v1";
    private const string ApplicationPurpose = "application-mutation-v1";
    internal string AdditionalData
    {
        get;
    }

    /// <summary>Keeps the exact browser digest and generation in native protected additional data, distinct from authentication authority.</summary>
    private BrowserRequestBinding(string digest, long generation, string purpose = Purpose) =>
        AdditionalData = string.Join(Separator, purpose, digest, generation.ToString(CultureInfo.InvariantCulture));

    /// <summary>Separates application JSON tokens from login/logout forms using only an already authenticated durable snapshot.</summary>
    internal static BrowserRequestBinding? ForApplications(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, ApplicationPurpose) : null;

    /// <summary>Separates catalogue JSON proof from application mutations and login/logout forms using the same observed durable generation.</summary>
    internal static BrowserRequestBinding? ForCatalogue(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, CataloguePurpose) : null;

    /// <summary>Binds claim assignment to the current durable session and a purpose specific to this editor.</summary>
    internal static BrowserRequestBinding? ForUserClaims(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, UserClaimPurpose) : null;

    /// <summary>Separates permanent account deletion and job resumption from all other browser mutation families.</summary>
    internal static BrowserRequestBinding? ForUserDeletion(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, UserDeletionPurpose) : null;

    /// <summary>Issues user profile proof only for the authenticated browser digest and its current durable generation.</summary>
    internal static BrowserRequestBinding? ForUsers(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, UserPurpose) : null;

    /// <summary>Binds role creation proof to the observed authenticated browser generation.</summary>
    internal static BrowserRequestBinding? ForRoles(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, RolePurpose) : null;

    /// <summary>Binds grant withdrawal proof to the observed authenticated browser generation.</summary>
    internal static BrowserRequestBinding? ForGrants(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, GrantPurpose) : null;

    /// <summary>Separates permission preparation from role creation using the authenticated durable browser generation.</summary>
    internal static BrowserRequestBinding? ForRolePermissions(string digest, long generation, BrowserContext row, DateTimeOffset now) =>
        generation > 0 && FromRead(digest, generation, row, now) is not null ? new(digest, generation, RolePermissionPurpose) : null;

    private const string ReconciliationPurpose = "browser-logout-reconciliation-v1";

    /// <summary>Binds only a verified immediate logout successor to its original generation in a separate native antiforgery purpose.</summary>
    internal static BrowserRequestBinding? FromLogoutReconciliation(BrowserGenerationProof proof, BrowserLogoutResult result, DateTimeOffset now) =>
        BrowserSessionPolicy.IsDigest(proof.Digest) && proof.Generation > 0 && proof.Generation < long.MaxValue &&
        result.Generation == proof.Generation + 1 && !result.RemoteReserved &&
        BrowserSessionPolicy.Current(result.ObservedAt, result.ObservedAt, result.ExpiresAt, now.UtcTicks)
            ? new(proof.Digest, proof.Generation, ReconciliationPurpose) : null;

    /// <summary>Allows zero only after a confirmed absent row for a newly issued browser proof; missing later generations never normalize to zero.</summary>
    internal static BrowserRequestBinding? FromRead(string browserDigest, long expectedGeneration, BrowserContext? row, DateTimeOffset now)
    {
        if (!BrowserSessionPolicy.IsDigest(browserDigest) || expectedGeneration < 0)
        {
            return null;
        }
        if (row is null)
        {
            return expectedGeneration == 0 ? new(browserDigest, 0) : null;
        }
        return row.Digest == browserDigest && BrowserSessionPolicy.Matches(row, expectedGeneration, now.UtcTicks)
            ? new(browserDigest, expectedGeneration) : null;
    }
}
