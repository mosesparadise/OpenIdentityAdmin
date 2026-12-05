using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Sends a fixed bearer-authenticated POST and accepts only an exact matching native creation receipt.</summary>
internal static class RoleCreationTransport
{
    private const string Bearer = "Bearer";

    /// <summary>Bounds the response and discards every upstream problem body and unrecognized response.</summary>
    internal static async Task<CreatedRole> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access, RoleCreation input, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target, RoleDirectoryRules.ApiPath));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.ParseAdd(IdentityWriteRequest.Json);
        request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(input, ApplicationJson.Options));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(IdentityWriteRequest.Json);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.Conflict)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (response.StatusCode != HttpStatusCode.Created || response.Headers.Location is not null || response.Headers.ETag is not null ||
            response.Content.Headers.ContentType?.MediaType != IdentityWriteRequest.Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        var receipt = ApplicationJson.Parse<CreatedRole>(bytes);
        if (response.Content.Headers.ContentLength is { } length && length != bytes.Length || receipt.ExpiresAt.Offset != TimeSpan.Zero ||
            receipt.Name != input.Name || !RoleDirectoryRules.IsValid(new RoleSummary(receipt.Id, receipt.Name, false)))
        {
            throw new InvalidDataException();
        }
        return receipt;
    }
}
