using System.Net;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;

/// <summary>Independently validate the observation, its schedule and every history entry before browser publication.</summary>
internal static class DashboardTransport
{
    private const int MaximumAttempts = 3;
    private const long SafeCount = 9007199254740991;
    private static readonly long MaximumTime = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    /// <summary>Reject unrelated, repeated or reordered rows and continuations that leave the requested window.</summary>
    internal static DashboardPage Parse(byte[] bytes, DashboardQuery query)
    {
        var page = ApplicationJson.Parse<DashboardPage>(bytes);
        if (page.Items is null || page.Items.Count > DashboardQuery.Size || page.ExpiresAt.Offset != TimeSpan.Zero ||
            page.ObservedAt < 0 || page.ObservedAt >= page.ExpiresAt.ToUnixTimeSeconds() + 1)
        {
            throw new InvalidDataException();
        }
        var previous = query.After;
        foreach (var item in page.Items)
        {
            if (item is null || !DashboardRules.Identifier(item.ApplicationId) || string.CompareOrdinal(previous, item.ApplicationId) >= 0 ||
                !Valid(item) || !DashboardStatus.Matches(item, page.ObservedAt, query))
            {
                throw new InvalidDataException();
            }
            previous = item.ApplicationId;
        }
        if (page.NextCursor is { } cursor && (page.Items.Count != DashboardQuery.Size || cursor != query.Position(previous!)))
        {
            throw new InvalidDataException();
        }
        return page;
    }

    /// <summary>Require a coherent job and one history per stable rule. Retired applications may have lost their schedule.</summary>
    private static bool Valid(DashboardItem item)
    {
        if (item.Issues is null || item.Issues.Count > DashboardRules.MaximumIssues || item.Attempts is < 0 or > MaximumAttempts ||
            !Time(item.CompletedAt) || !Time(item.DueAt) || !Time(item.LeaseUntil) ||
            item.DueAt.HasValue != (item.Revision != Guid.Empty) || item.DueAt.HasValue != (item.CompletedAt.HasValue || item.Attempts > 0) ||
            item.CompletedAt >= item.DueAt || item.CompletedAt >= item.LeaseUntil ||
            item.LeaseUntil.HasValue != (item.Attempts > 0) || item.LeaseUntil > item.DueAt ||
            !item.Retired && item.CompletedAt is null && item.Issues.Count > 0)
        {
            return false;
        }
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (var issue in item.Issues)
        {
            if (issue is null || DashboardRules.Rule(issue.Reason) is not { } rule || !seen.Add(rule) ||
                issue.Version != DashboardRules.Version || issue.Occurrences is < 1 or > SafeCount ||
                issue.FirstSeenAt < 0 || issue.FirstSeenAt > issue.OpenedAt || issue.OpenedAt > issue.LastSeenAt ||
                issue.LastSeenAt > issue.ResolvedAt || !Time(issue.ResolvedAt) || !Time(issue.LastSeenAt) ||
                (issue.ResolvedAt ?? issue.LastSeenAt) > item.CompletedAt)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Keep all optional timestamps within the common UTC range.</summary>
    private static bool Time(long? seconds) => seconds is null || seconds >= 0 && seconds <= MaximumTime;

    /// <summary>Rebuild the exact destination, precondition and confirmation from the admitted command.</summary>
    internal static async Task<EvaluationReceipt> EvaluateAsync(HttpClient client, Uri target, BrowserAccessCredential access,
        EvaluationRequest command, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target, EvaluationRequest.Path(command.ApplicationId, false)));
        request.Headers.IfMatch.ParseAdd(command.Version);
        var bytes = await DirectoryTransport.PostAsync(client, request, access, new EvaluationConfirmation(true), HttpStatusCode.OK, token);
        var receipt = ApplicationJson.Parse<EvaluationReceipt>(bytes);
        return receipt.ApplicationId == command.ApplicationId && receipt.ExpiresAt.Offset == TimeSpan.Zero
            ? receipt : throw new InvalidDataException();
    }
}
