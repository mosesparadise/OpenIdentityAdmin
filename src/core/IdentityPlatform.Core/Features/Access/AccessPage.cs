using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.Access;

/// <summary>Describes recorded issuer state. Only authorization rows carry an actionable identifier.</summary>
/// <example><code>var row = new AccessEntry(null, "user", null, "ordinary", "ended", start, expiry);</code></example>
public sealed record AccessEntry(string? AuthorizationId, string? Subject, string? Client, string Kind, string Status,
    DateTimeOffset CreatedAt, DateTimeOffset? EndsAt);

/// <summary>Returns a newest-first window with a continuation for the same filters and a separate authority deadline.</summary>
/// <example><code>var page = new AccessPage([row], 25, null, deadline);</code></example>
public sealed record AccessPage([property: MaxLength(ApplicationListQuery.MaximumSize)] IReadOnlyList<AccessEntry> Items,
    int PageSize, string? NextCursor, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Confirms one operator decision using only a finite audit reason.</summary>
/// <example><code>var request = new RevokeAccess("account-request", true);</code></example>
public sealed record RevokeAccess(string Reason, bool Confirmed)
{
    internal const string Request = "account-request", Security = "security-review";
    /// <summary>Rejects free text and unconfirmed changes.</summary>
    internal bool Valid() => Confirmed && Reason is Request or Security;
}

/// <summary>Reports the persisted status after withdrawal or an authorized repeat.</summary>
/// <example><code>var result = new RevokedAccess(id, "revoked", deadline);</code></example>
public sealed record RevokedAccess(string AuthorizationId, string Status, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Names the shared versioned routes and separate read capabilities.</summary>
internal static class AccessRoutes
{
    internal const string Grants = "/authorizations", Tokens = "/tokens", Sessions = "/sessions";
    internal const string Revoke = Grants + "/{id}/revoke", Proof = Grants + "/antiforgery/token";
    internal const string Api = "/api/v1", Browser = "/bff" + Api;
    internal const string GrantRead = "grants.read", SessionRead = "sessions.read", Withdraw = "grants.revoke";
    internal const string Revoked = "revoked", Format = "D", Suffix = "/revoke";

    /// <summary>Builds the concrete route only from a canonical native identifier.</summary>
    internal static string? Path(string id) => Guid.TryParseExact(id, Format, out var key) && id == key.ToString()
        ? Grants + '/' + id + Suffix : null;
}
