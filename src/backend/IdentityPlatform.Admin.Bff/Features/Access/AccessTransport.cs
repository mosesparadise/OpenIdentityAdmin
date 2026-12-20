using System.Net;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Access;

/// <summary>Sends a fixed bearer-authenticated POST and accepts only an exact matching native withdrawal receipt.</summary>
internal static class AccessTransport
{
    /// <summary>Bounds the response and discards every upstream problem body and unrecognized response.</summary>
    internal static async Task<RevokedAccess> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access, string id, RevokeAccess input, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target, AccessRoutes.Api + AccessRoutes.Path(id)));
        var bytes = await DirectoryTransport.PostAsync(client, request, access, input, HttpStatusCode.OK, token);
        var receipt = ApplicationJson.Parse<RevokedAccess>(bytes);
        if (receipt.ExpiresAt.Offset != TimeSpan.Zero ||
            receipt.AuthorizationId != id || receipt.Status != AccessRoutes.Revoked)
        {
            throw new InvalidDataException();
        }
        return receipt;
    }

    /// <summary>Constructs a fixed path with canonical escaped values. Never forwards raw browser query data.</summary>
    internal static Task<AccessPage> ReadAsync(HttpClient client, Uri target, BrowserAccessCredential access, string route,
        AccessQuery query, CancellationToken token) => DirectoryTransport.FetchAsync(client,
            new UriBuilder(new Uri(target, AccessRoutes.Api + route)) { Query = query.Query }.Uri, access, bytes => Parse(bytes, route, query), token);

    /// <summary>Rejects unexpected identifiers, extra fields, malformed continuations and mismatched filters before publication.</summary>
    private static AccessPage Parse(byte[] bytes, string route, AccessQuery query)
    {
        var page = ApplicationJson.Parse<AccessPage>(bytes);
        if (page.PageSize != query.Size || page.ExpiresAt.Offset != TimeSpan.Zero || page.Items is null ||
            page.Items.Count > query.Size || page.NextCursor is not null && page.Items.Count != query.Size ||
            !AccessQuery.Continuation(page.NextCursor, out _, out _) ||
            page.Items.Any(row => row is null || !Matches(row, route, query)))
        {
            throw new InvalidDataException();
        }
        return page;
    }

    /// <summary>Allows actionable identifiers only on grants and never associates issuer sessions with clients.</summary>
    private static bool Matches(AccessEntry row, string route, AccessQuery query) =>
        (route == AccessRoutes.Grants ? row.AuthorizationId is { } id && AccessRoutes.Path(id) != null : row.AuthorizationId is null) &&
        (route == AccessRoutes.Sessions ? row.Client is null : ApplicationEditorRules.IsText(row.Client, AccessQuery.MaximumField)) &&
        (row.Subject is null || ApplicationEditorRules.IsText(row.Subject, AccessQuery.SubjectLength)) &&
        ApplicationEditorRules.IsText(row.Kind, AccessQuery.MaximumField) && ApplicationEditorRules.IsText(row.Status, AccessQuery.MaximumField) &&
        (query.Subject is null || row.Subject == query.Subject) && (query.Client is null || row.Client == query.Client) &&
        (query.Status is null || row.Status == query.Status) && row.CreatedAt.Offset == TimeSpan.Zero &&
        (query.From is null || row.CreatedAt.UtcDateTime >= query.From && row.CreatedAt.UtcDateTime < query.Until) &&
        (query.Boundary is null || row.CreatedAt.UtcDateTime <= query.Boundary);
}
