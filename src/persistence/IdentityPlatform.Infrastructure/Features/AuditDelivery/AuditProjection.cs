using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using static IdentityPlatform.Core.Features.Audit.SessionAuditRules;

namespace IdentityPlatform.Infrastructure.Features.AuditDelivery;

/// <summary>Use the same reviewed labels, identity restrictions and correlation derivation for search and delivery.</summary>
internal static class AuditProjection
{
    internal const string Actor = "unattributed", BrowserTarget = "browser-session", TicketTarget = "session-ticket";
    internal static readonly Dictionary<BrowserMutation, string> BrowserActions = new()
    {
        [BrowserMutation.Start] = Started,
        [BrowserMutation.Reserve] = Reserved,
        [BrowserMutation.Establish] = Established,
        [BrowserMutation.Deny] = Denied,
        [BrowserMutation.Logout] = Logout,
        [BrowserMutation.RemotePending] = Pending,
        [BrowserMutation.Return] = Returned
    };
    internal static readonly Dictionary<SessionMutation, string> TicketActions = new()
    {
        [SessionMutation.Create] = Created,
        [SessionMutation.Renew] = Renewed,
        [SessionMutation.Revoke] = Revoked
    };

    /// <summary>Never expose the source selector, digest, client name, unreviewed label or action-specific payload.</summary>
    internal static AuditEntry Platform(SecurityAuditIntent row) => new(DateTimeOffset.FromUnixTimeSeconds(row.OccurredAt),
        AuditRules.Actions.Contains(row.Event) ? row.Event : AuditRules.Withheld,
        AuditRules.Outcomes.Contains(row.Outcome) ? row.Outcome : AuditRules.Withheld,
        AuditRules.Actors.Contains(row.ActorType) ? row.ActorType : AuditRules.Withheld,
        AuditRules.IdentifiedActors.Contains(row.ActorType) && AuditRules.Identifier(row.ActorId) ? row.ActorId : null,
        AuditRules.Targets.Contains(row.TargetType) ? row.TargetType : AuditRules.Withheld,
        AuditRules.IdentifiedTargets.Contains(row.TargetType) && AuditRules.Identifier(row.TargetId) ? row.TargetId : null,
        AuditRules.Correlation(row.CorrelationId), row.RelatedCorrelationId is { } related ? AuditRules.Correlation(related) : null);

    /// <summary>Never attribute a browser or ticket transition to an initiating account.</summary>
    internal static AuditEntry Session(long ticks, string action, string target, Guid correlation, Guid? related) =>
        new(new(ticks, TimeSpan.Zero), action, Committed, Actor, null, target, null,
            AuditRules.Correlation(correlation), related is { } source ? AuditRules.Correlation(source) : null);
}
