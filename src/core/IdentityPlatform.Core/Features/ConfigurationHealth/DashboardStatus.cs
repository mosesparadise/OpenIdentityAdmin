using System.ComponentModel.DataAnnotations;
using IdentityPlatform.Core.Features.Directories;

namespace IdentityPlatform.Core.Features.ConfigurationHealth;

/// <summary>One fixed rule history with UTC epoch seconds for the first and latest episode.</summary>
/// <example><code>var open = issue.ResolvedAt is null;</code></example>
public sealed record DashboardIssue(string Reason, int Version, long FirstSeenAt, long OpenedAt, long LastSeenAt, long? ResolvedAt, long Occurrences);

/// <summary>Last durable evidence and independent schedule state for one managed application.</summary>
/// <example><code>var latest = item.CompletedAt is long time ? DateTimeOffset.FromUnixTimeSeconds(time) : (DateTimeOffset?)null;</code></example>
public sealed record DashboardItem(string ApplicationId, bool Retired, Guid Revision, long? CompletedAt, long? DueAt,
    long? LeaseUntil, int Attempts, [property: MaxLength(DashboardRules.MaximumIssues)] IReadOnlyList<DashboardIssue> Issues);

/// <summary>One bounded observation under the original permission deadline.</summary>
/// <example><code>var cursor = page.NextCursor; // Retain the original filters.</code></example>
public sealed record DashboardPage([property: MaxLength(DashboardQuery.Size)] IReadOnlyList<DashboardItem> Items,
    long ObservedAt, string? NextCursor, DateTimeOffset ExpiresAt, bool CanEvaluate, bool CanReadApplications, bool CanReadAudit) : IDirectoryObservation;

/// <summary>Keep work state separate from the last observation. Resolution is a property of a specific issue.</summary>
internal static class DashboardStatus
{
    /// <summary>Match the SQL selection independently at both the producer and consumer before releasing results.</summary>
    internal static bool Matches(DashboardItem item, long now, DashboardQuery query)
    {
        if (query.Application is not null && item.ApplicationId != query.Application ||
            query.After is not null && string.CompareOrdinal(item.ApplicationId, query.After) <= 0)
        {
            return false;
        }
        var issues = item.Issues.Where(issue => query.Rule is null || query.Rule == DashboardRules.Rule(issue.Reason));
        if (query.Rule is not null && !issues.Any())
        {
            return false;
        }
        if (query.State is null || query.State == DashboardQuery.Retired)
        {
            return query.State is null || item.Retired;
        }
        return !item.Retired && query.State switch
        {
            DashboardQuery.Open => issues.Any(issue => issue.ResolvedAt is null),
            DashboardQuery.Resolved => issues.Any(issue => issue.ResolvedAt.HasValue),
            DashboardQuery.Clean => item.CompletedAt.HasValue && item.Issues.All(issue => issue.ResolvedAt.HasValue),
            DashboardQuery.Pending => item.CompletedAt is null,
            DashboardQuery.Running => item.LeaseUntil > now,
            DashboardQuery.Interrupted => item.LeaseUntil <= now,
            _ => false
        };
    }
}
