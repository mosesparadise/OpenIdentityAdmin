using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Persist manual findings, schedule and one redacted audit intent together under the caller's transaction.</summary>
internal static class EvaluationAudit
{
    private const string Actor = "User", Target = "Application", Accepted = "Accepted";

    /// <summary>Bind the event to the exact completed revision. Verify all persisted evidence before allowing commit.</summary>
    internal static async Task SaveAsync(PlatformDbContext db, EvaluationRequest request, string actor, CancellationToken token)
    {
        var id = request.ApplicationId;
        var entry = db.ChangeTracker.Entries<ConfigurationJob>().Single(row => row.Entity.ApplicationId == id);
        var job = entry.Entity;
        if (db.Database.CurrentTransaction is null || entry.State is not (EntityState.Added or EntityState.Modified) ||
            job.Revision == request.Revision || job.Attempts != 0 || job.CompletedAt is not { } completed)
        {
            throw new InvalidOperationException();
        }
        var audit = db.Add(Create(actor, id, completed)).Entity;
        var issues = db.Set<ConfigurationIssue>().Local.Where(row => row.ApplicationId == id).OrderBy(row => row.Rule).ToArray();
        var expected = FactorBinding.Digest(new
        {
            audit,
            job,
            issues
        });
        await db.SaveChangesAsync(token);
        var saved = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, token);
        var schedule = await db.Set<ConfigurationJob>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token);
        var history = await db.Set<ConfigurationIssue>().AsNoTracking().Where(row => row.ApplicationId == id)
            .OrderBy(row => row.Rule).ToArrayAsync(token);
        if (expected != FactorBinding.Digest(new
        {
            audit = saved,
            job = schedule,
            issues = history
        }))
        {
            throw new InvalidDataException();
        }
    }

    /// <summary>Only public references and the completion time enter the journal. No rule inputs or issue content are retained here.</summary>
    internal static SecurityAuditIntent Create(string actor, string id, long completed)
    {
        ConfigurationReport.RequireIdentifier(actor);
        ConfigurationReport.RequireIdentifier(id);
        return new()
        {
            Event = AuditRules.ConfigurationEvaluated,
            ActorType = Actor,
            ActorId = actor,
            TargetType = Target,
            TargetId = id,
            Outcome = Accepted,
            OccurredAt = completed
        };
    }
}
