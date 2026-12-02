using System.Net;
using System.Net.Http.Headers;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Reads one page from the configured management API with a server-held credential and strict projection bounds.</summary>
internal static class UserDirectoryTransport
{
    private const string Json = "application/json";
    private const string Bearer = "Bearer";
    private static readonly UpperInvariantLookupNormalizer Names = new();

    /// <summary>Sends one GET, discards upstream errors and validates the actual byte count independently of declared response length.</summary>
    internal static async Task<UserPage> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access, ApplicationListQuery query, CancellationToken token)
    {
        var url = ApplicationProxyTransport.ListUri(new Uri(target, UserDirectoryRules.ApiPath), query);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes || response.Headers.ETag is not null || response.Headers.Location is not null)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        if (response.Content.Headers.ContentLength is { } length && bytes.Length != length)
        {
            throw new InvalidDataException();
        }
        return Parse(bytes, query);
    }

    /// <summary>Requires the requested page, unique finite accounts and a normalized literal username prefix.</summary>
    internal static UserPage Parse(byte[] bytes, ApplicationListQuery query)
    {
        var page = ApplicationJson.Parse<UserPage>(bytes);
        var prefix = Names.NormalizeName(query.Search);
        if (page.Page != query.Page || page.PageSize != query.PageSize || page.ExpiresAt.Offset != TimeSpan.Zero ||
            page.Items is null || page.Items.Count > query.PageSize || page.HasMore && page.Items.Count != query.PageSize ||
            page.Items.Any(item => item is null || !UserDirectoryRules.IsValid(item) || !Names.NormalizeName(item.UserName).StartsWith(prefix, StringComparison.Ordinal)) ||
            page.Items.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count() != page.Items.Count)
        {
            throw new InvalidDataException();
        }
        return page;
    }
}
