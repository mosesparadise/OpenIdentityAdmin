using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditRetention;

/// <summary>Keys stay inside the planner. Do not materialize identities, bindings, ticket digests or payloads.</summary>
internal sealed record AuditKey(Guid Id, Guid Correlation, bool Referenced, bool Review);

/// <summary>Read one oldest window per journal plus a lookahead. Preserve each provider's native ordering for ties.</summary>
internal static class AuditWindow
{
    internal const int Limit = 128;
    private const string Deployment = "deployment-operator", SubjectJob = "SubjectGrantJob";

    /// <summary>Include all restrictive and cascading audit dependencies. Retain deployment receipts and unreviewed actions.</summary>
    internal static Task<AuditKey[]> PlatformAsync(PlatformDbContext db, long cutoff, CancellationToken token) =>
        db.Set<SecurityAuditIntent>().Where(row => row.OccurredAt < cutoff)
            .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id).Take(Limit + 1)
            .Select(row => new AuditKey(row.Id, row.CorrelationId,
                row.RelatedCorrelationId != null || row.ActorType == Deployment || row.TargetType == SubjectJob ||
                db.Set<ApplicationLifecycleAuditDetail>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationCloneAuditDetail>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationKeyAuditDetail>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationConsentAudit>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationRetirement>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationGrantApproval>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<ApplicationGrantAudit>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<SubjectGrantApproval>().Any(detail => detail.AuditId == row.Id) ||
                db.Set<CatalogueDeletion>().Any(detail => detail.AdmissionAuditId == row.Id) ||
                db.Set<CatalogueDeletion>().Any(detail => detail.CompletionAuditId == row.Id) ||
                db.Set<RolePermissionAuditDetail>().Any(detail => detail.AuditId == row.Id),
                row.OccurredAt < 0 || !KnownAction(row.Event))).ToArrayAsync(token);

    /// <summary>Use an ordinal comparison on the bounded projection only. Unrecognized events always require review.</summary>
    private static bool KnownAction(string action) => Core.Features.Audit.AuditRules.Actions.Contains(action);

    /// <summary>Reserve logout reconciliation evidence even if the browser context has since expired.</summary>
    internal static Task<AuditKey[]> BrowserAsync(AdminSessionDbContext db, long cutoff, CancellationToken token) =>
        db.Set<BrowserSessionAudit>().Where(row => row.OccurredAt < cutoff)
            .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id).Take(Limit + 1)
            .Select(row => new AuditKey(row.Id, row.CorrelationId,
                row.RelatedCorrelationId != null || row.Operation == BrowserMutation.Logout,
                row.OccurredAt < 0 || !Enum.IsDefined(row.Operation))).ToArrayAsync(token);

    /// <summary>Correlate ticket bindings inside the store, including retained browser and login state.</summary>
    internal static Task<AuditKey[]> TicketsAsync(AdminSessionDbContext db, long cutoff, CancellationToken token) =>
        db.Set<AdminSessionAudit>().Where(row => row.OccurredAt < cutoff)
            .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id).Take(Limit + 1)
            .Select(row => new AuditKey(row.Id, row.CorrelationId,
                db.Set<AdminSessionTicket>().Any(ticket => ticket.Digest == row.Digest) ||
                db.Set<BrowserContext>().Any(context => context.TicketDigest == row.Digest) ||
                db.Set<BrowserLoginIntent>().Any(intent => intent.TicketDigest == row.Digest),
                row.OccurredAt < 0 || row.Outcome != SessionMutationOutcome.Committed ||
                !Enum.IsDefined(row.Operation))).ToArrayAsync(token);
}
