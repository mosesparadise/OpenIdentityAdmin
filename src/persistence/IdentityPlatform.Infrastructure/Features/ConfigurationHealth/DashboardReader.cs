using IdentityPlatform.Core.Features.ConfigurationHealth;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Read one authorized application window and its bounded histories in a single database statement.</summary>
internal static class DashboardReader
{
    /// <summary>Use ordinal order for both the seek and joins. Never materialize native registrations or their secrets.</summary>
    internal static async Task<DashboardPage> ReadAsync(PlatformDbContext db, DashboardQuery query, long now,
        DateTimeOffset expiry, CancellationToken token)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var policies = Filter(db, query, now, ordinal);
        var window = policies.OrderBy(row => EF.Functions.Collate(row.ApplicationId, ordinal)).Take(DashboardQuery.Size + 1);
        var rows = await (from policy in window
                          join job in db.Set<ConfigurationJob>() on EF.Functions.Collate(policy.ApplicationId, ordinal) equals job.ApplicationId into jobs
                          from job in jobs.DefaultIfEmpty()
                          select new
                          {
                              policy.ApplicationId,
                              policy.Retired,
                              Job = job,
                              Issues = db.Set<ConfigurationIssue>().Where(issue => issue.ApplicationId == EF.Functions.Collate(policy.ApplicationId, ordinal))
                                  .OrderBy(issue => issue.Rule).ToArray()
                          }).AsNoTracking().AsSingleQuery().ToArrayAsync(token);
        // EF appends the policy key when shaping collections. Ordering by its collated alias again breaks SQL Server.
        var items = rows.OrderBy(row => row.ApplicationId, StringComparer.Ordinal).Take(DashboardQuery.Size).Select(row => Project(row.ApplicationId, row.Retired, row.Job, row.Issues)).ToArray();
        if (items.Any(item => !DashboardStatus.Matches(item, now, query)))
        {
            throw new InvalidDataException();
        }
        return new(items, now, rows.Length > DashboardQuery.Size ? query.Position(items[^1].ApplicationId) : null, expiry, false, false, false);
    }

    /// <summary>Apply state and optional rule to the same issue before the page limit. Never infer success from absent work.</summary>
    private static IQueryable<ApplicationPolicy> Filter(PlatformDbContext db, DashboardQuery query, long now, string ordinal)
    {
        var policies = db.Set<ApplicationPolicy>().AsQueryable();
        if (query.Application is { } key)
        {
            policies = policies.Where(row => EF.Functions.Collate(row.ApplicationId, ordinal) == key);
        }
        if (query.After is { } after)
        {
            policies = policies.Where(row => EF.Functions.Collate(row.ApplicationId, ordinal).CompareTo(after) > 0);
        }
        if (query.State is not null)
        {
            var retired = query.State == DashboardQuery.Retired;
            policies = policies.Where(row => row.Retired == retired);
        }
        var issues = db.Set<ConfigurationIssue>().AsQueryable();
        if (query.Rule is { } reason)
        {
            var rule = ConfigurationIssue.Identify(reason);
            var selected = issues.Where(issue => issue.Rule == rule);
            policies = policies.Where(row => selected.Any(issue => issue.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal)));
            if (query.State is DashboardQuery.Open or DashboardQuery.Resolved)
            {
                issues = selected;
            }
        }
        return ByState(db, policies, issues, query.State, now, ordinal);
    }

    /// <summary>Use the fixed claim lifetime even when the final retry has a longer cooldown.</summary>
    private static IQueryable<ApplicationPolicy> ByState(PlatformDbContext db, IQueryable<ApplicationPolicy> policies,
        IQueryable<ConfigurationIssue> issues, string? state, long now, string ordinal)
    {
        var jobs = db.Set<ConfigurationJob>();
        var completed = jobs.Where(job => job.CompletedAt.HasValue);
        var active = jobs.Where(job => job.Attempts > 0);
        var threshold = now - ConfigurationJob.LeaseSeconds;
        return state switch
        {
            DashboardQuery.Open => policies.Where(row => issues.Any(issue =>
                issue.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal) && issue.ResolvedAt == null)),
            DashboardQuery.Resolved => policies.Where(row => issues.Any(issue =>
                issue.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal) && issue.ResolvedAt != null)),
            DashboardQuery.Clean => policies.Where(row =>
                completed.Any(job => job.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal)) &&
                !issues.Any(issue => issue.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal) && issue.ResolvedAt == null)),
            DashboardQuery.Pending => policies.Where(row => !completed.Any(job => job.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal))),
            DashboardQuery.Running => policies.Where(row => active.Any(job =>
                job.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal) && job.ClaimedAt > threshold)),
            DashboardQuery.Interrupted => policies.Where(row => active.Any(job =>
                job.ApplicationId == EF.Functions.Collate(row.ApplicationId, ordinal) && job.ClaimedAt <= threshold)),
            _ => policies
        };
    }

    /// <summary>Reject padded joins and unknown stored reasons before exposing any part of the page.</summary>
    internal static DashboardItem Project(string id, bool retired, ConfigurationJob? job, ConfigurationIssue[] issues)
    {
        ConfigurationReport.RequireIdentifier(id);
        if (job is not null && (job.ApplicationId != id || job.Revision == Guid.Empty) ||
            issues.Any(issue => issue.ApplicationId != id || issue.Version != DashboardRules.Version ||
                issue.Rule != ConfigurationIssue.Identify(issue.Reason)))
        {
            throw new InvalidDataException();
        }
        return new(id, retired, job?.Revision ?? Guid.Empty, job?.CompletedAt, job?.DueAt,
            job?.Attempts > 0 ? checked(job.ClaimedAt + ConfigurationJob.LeaseSeconds) : null, job?.Attempts ?? 0,
            issues.Select(issue => new DashboardIssue(issue.Reason, issue.Version, issue.FirstSeenAt, issue.OpenedAt,
                issue.LastSeenAt, issue.ResolvedAt, issue.Occurrences)).ToArray());
    }
}
