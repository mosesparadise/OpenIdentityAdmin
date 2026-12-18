using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.Audit;

/// <summary>Limits a session audit read to the current administrator's live audit permission deadline.</summary>
/// <example><code>var deadline = access.ExpiresAt;</code></example>
public sealed record SessionAuditAccess(DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Keep browser and ticket vocabulary separate from the platform journal and from each other.</summary>
internal static class SessionAuditRules
{
    internal const string Route = AuditRules.Route + "/session-access", Path = AuditRules.ApiPath + "/session-access";
    internal const string Journal = "journal", Browser = "browser", Ticket = "ticket", Committed = "Committed";
    internal const string Started = "BrowserLoginStarted", Reserved = "BrowserLoginReserved", Established = "BrowserLoginEstablished";
    internal const string Denied = "BrowserLoginDenied", Logout = "BrowserLogout", Pending = "BrowserLogoutPending", Returned = "BrowserLogoutReturned";
    internal const string Created = "TicketCreated", Renewed = "TicketRenewed", Revoked = "TicketRevoked";
    internal static readonly string[] Transitions = [Started, Reserved, Established, Denied, Logout, Pending, Returned];
    internal static readonly string[] Mutations = [Created, Renewed, Revoked];
}
