using System.Data;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Claim separately from evaluation. Only a complete, current result for one application can change its issues.</summary>
internal static class ConfigurationEvaluation
{
    /// <summary>Commit the attempt first. Delete only abandoned schedule state for a permanently retired policy.</summary>
    internal static async Task<EvaluationLease?> ClaimAsync(PlatformDbContext db, string id, long now, CancellationToken token)
    {
        ConfigurationReport.RequireIdentifier(id);
        var policy = await db.Set<ApplicationPolicy>().Where(row => row.ApplicationId == id)
            .Select(row => new { row.ApplicationId, row.Retired }).SingleAsync(token);
        var job = await db.Set<ConfigurationJob>().SingleOrDefaultAsync(row => row.ApplicationId == id, token);
        if (policy.ApplicationId != id || job is not null && job.ApplicationId != id)
        {
            throw new InvalidDataException();
        }
        if (policy.Retired)
        {
            if (job is not null && !job.Active(now))
            {
                db.Remove(job);
                await SaveClaimAsync(db, id, false, token);
            }
            return null;
        }
        var creating = job is null;
        job ??= db.Add(new ConfigurationJob { ApplicationId = id }).Entity;
        var lease = job.Claim(now);
        return lease is not null && await SaveClaimAsync(db, id, creating, token) ? lease : null;
    }

    /// <summary>Accept an insert race only with evidence of a competing claim. Other storage failures remain failures.</summary>
    private static async Task<bool> SaveClaimAsync(PlatformDbContext db, string id, bool creating, CancellationToken token)
    {
        try
        {
            await db.SaveChangesAsync(token);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException) when (creating)
        {
            if (!await db.Set<ConfigurationJob>().AnyAsync(row => row.ApplicationId == id, token))
            {
                throw;
            }
            return false;
        }
    }

    /// <summary>Revalidate ownership at both ends. Optimistic revision guards against a competing commit while reading dependencies.</summary>
    internal static async Task<bool> RunAsync(PlatformDbContext db, EvaluationLease lease, TimeProvider clock, CancellationToken token)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        var job = await db.Set<ConfigurationJob>().SingleOrDefaultAsync(row => row.ApplicationId == lease.ApplicationId, token);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (job is null || !job.Owns(lease, now))
        {
            return false;
        }
        var policy = await db.Set<ApplicationPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == lease.ApplicationId, token);
        if (policy.Retired || policy.ApplicationId != lease.ApplicationId)
        {
            return false;
        }
        var result = (await ConfigurationReport.EvaluateAsync(db, [policy], now, token)).Single();
        await ReconcileAsync(db, result, now, token);
        var completed = clock.GetUtcNow().ToUnixTimeSeconds();
        if (completed < now || !job.Owns(lease, completed))
        {
            return false;
        }
        job.Complete(lease, completed);
        await db.SaveChangesAsync(token);
        var commit = clock.GetUtcNow().ToUnixTimeSeconds();
        if (commit < completed || commit >= checked(lease.ClaimedAt + ConfigurationJob.LeaseSeconds))
        {
            return false;
        }
        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(token);
        return true;
    }

    /// <summary>Stage one full result in an existing write transaction. The caller owns the atomic audit save and final commit.</summary>
    internal static async Task<EvaluationOutcome> StageAsync(PlatformDbContext db, EvaluationRequest request, TimeProvider clock, CancellationToken token)
    {
        ConfigurationReport.RequireIdentifier(request.ApplicationId);
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException();
        }
        var id = request.ApplicationId;
        var policy = await db.Set<ApplicationPolicy>().AsNoTracking().SingleOrDefaultAsync(row => row.ApplicationId == id, token);
        if (policy is null || policy.Retired || policy.ApplicationId != id)
        {
            return EvaluationOutcome.Unavailable;
        }
        var job = await db.Set<ConfigurationJob>().SingleOrDefaultAsync(row => row.ApplicationId == id, token);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (job is not null && job.ApplicationId != id)
        {
            throw new InvalidDataException();
        }
        if ((job?.Revision ?? Guid.Empty) != request.Revision)
        {
            return EvaluationOutcome.Stale;
        }
        job ??= db.Add(new ConfigurationJob { ApplicationId = id }).Entity;
        if (!job.CanEvaluate(request.Revision, now))
        {
            return EvaluationOutcome.Busy;
        }
        var result = (await ConfigurationReport.EvaluateAsync(db, [policy], now, token)).Single();
        await ReconcileAsync(db, result, now, token);
        var completed = clock.GetUtcNow().ToUnixTimeSeconds();
        if (completed < now)
        {
            throw new InvalidOperationException();
        }
        job.CompleteInteractive(request.Revision, completed);
        return EvaluationOutcome.Staged;
    }

    /// <summary>Reconcile one explicit result, including a successful empty rule set. Never infer health from absence in a page.</summary>
    private static async Task ReconcileAsync(PlatformDbContext db, ConfigurationFinding result, long now, CancellationToken token)
    {
        var reasons = result.Rules.ToDictionary(ConfigurationIssue.Identify);
        var issues = await db.Set<ConfigurationIssue>().Where(row => row.ApplicationId == result.ApplicationId).ToArrayAsync(token);
        foreach (var issue in issues)
        {
            if (issue.ApplicationId != result.ApplicationId)
            {
                throw new InvalidDataException();
            }
            reasons.Remove(issue.Rule, out var reason);
            issue.Observe(reason, now);
        }
        foreach (var reason in reasons.Values)
        {
            db.Add(ConfigurationIssue.Open(result.ApplicationId, reason, now));
        }
    }
}

/// <summary>Only staged work may be persisted alongside the sanitized administrator event.</summary>
internal enum EvaluationOutcome
{
    Unavailable, Stale, Busy, Staged
}
