using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Admin.Bff.Features.Audit;

/// <summary>Validates a bounded projection from the one configured resource, never echoing the upstream response.</summary>
internal static class AuditTransport
{
    /// <summary>Rebuilds the fixed path from canonical filter values and attaches the server-held bearer once.</summary>
    internal static Task<AuditPage> ReadAsync(HttpClient client, Uri target, BrowserAccessCredential access, AuditQuery query, CancellationToken token) =>
        DirectoryTransport.FetchAsync(client, new UriBuilder(new Uri(target, AuditRules.ApiPath)) { Query = query.Query }.Uri,
            access, bytes => Parse(bytes, query), token);

    /// <summary>Rejects out-of-range rows, secret-shaped identifiers, mismatched pages and unbound continuation values.</summary>
    internal static AuditPage Parse(byte[] bytes, AuditQuery query)
    {
        var page = ApplicationJson.Parse<AuditPage>(bytes);
        var start = page.From.ToUnixTimeSeconds();
        var end = page.Until.ToUnixTimeSeconds();
        if (page.PageSize != query.Size || page.Items is null || page.Items.Count > page.PageSize || page.ExpiresAt.Offset != TimeSpan.Zero ||
            !Second(page.From) || !Second(page.Until) || !AuditQuery.Window(start, end) ||
            (query.From.HasValue ? query.From != start || query.Until != end :
                start != Math.Max(0, end - (long)TimeSpan.FromDays(AuditQuery.DefaultDays).TotalSeconds)) ||
            page.NextCursor is { } next && (next.Length > AuditQuery.MaxField || page.Items.Count != page.PageSize ||
                query.Continue(next) is not { } position || position.From != start || position.Until != end ||
                position.Last != page.Items[^1]?.OccurredAt.ToUnixTimeSeconds() || position.Id == query.Id))
        {
            throw new InvalidDataException();
        }
        var previous = query.Last ?? end;
        foreach (var item in page.Items)
        {
            if (item is null || !AuditRules.Public(item) || !Second(item.OccurredAt) || item.OccurredAt < page.From ||
                item.OccurredAt >= page.Until || item.OccurredAt.ToUnixTimeSeconds() > previous ||
                query.Action is not null && item.Action != query.Action || query.Outcome is not null && item.Outcome != query.Outcome ||
                query.Actor is not null && item.ActorId != query.Actor || query.Target is not null && item.TargetId != query.Target)
            {
                throw new InvalidDataException();
            }
            previous = item.OccurredAt.ToUnixTimeSeconds();
        }
        return page;
    }

    /// <summary>Match exact whole UTC seconds from the platform journal.</summary>
    private static bool Second(DateTimeOffset value) => value.Offset == TimeSpan.Zero && value.Ticks % TimeSpan.TicksPerSecond == 0;
}
