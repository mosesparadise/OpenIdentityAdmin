using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Directories;

/// <summary>Reads one page from the configured management API with a server-held credential and strict projection bounds.</summary>
internal static class DirectoryTransport
{
    private const string Json = "application/json";
    private const string Bearer = "Bearer";

    /// <summary>Sends one GET, discards upstream errors and verifies the actual byte count against declared response length.</summary>
    internal static async Task<T> SendAsync<T>(HttpClient client, Uri target, string path, BrowserAccessCredential access, ApplicationListQuery query,
        Func<byte[], ApplicationListQuery, T> parse, CancellationToken token)
    {
        return await FetchAsync(client, new Uri(ApplicationProxyTransport.ListUri(new Uri(target, path), query)), access, bytes => parse(bytes, query), token);
    }

    /// <summary>Accepts a fixed destination constructed from a validated collection and parsed query.</summary>
    internal static async Task<T> FetchAsync<T>(HttpClient client, Uri url, BrowserAccessCredential access, Func<byte[], T> parse, CancellationToken token, bool allowMissing = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(Json));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
            allowMissing && response.StatusCode == HttpStatusCode.NotFound)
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
        return parse(bytes);
    }

    /// <summary>Send only the validated command and reject redirects, extraneous headers and unexpected statuses.</summary>
    internal static async Task<byte[]> PostAsync<T>(HttpClient client, HttpRequestMessage request,
        BrowserAccessCredential access, T input, HttpStatusCode expected, CancellationToken token)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.ParseAdd(IdentityWriteRequest.Json);
        request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(input, ApplicationJson.Options));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(IdentityWriteRequest.Json);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound ||
            expected == HttpStatusCode.Accepted && response.StatusCode == HttpStatusCode.Conflict ||
            request.Headers.IfMatch.Count != 0 && response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (response.StatusCode != expected || response.Headers.Location is not null || response.Headers.ETag is not null ||
            response.Content.Headers.ContentType?.MediaType != IdentityWriteRequest.Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        return response.Content.Headers.ContentLength is { } length && length != bytes.Length ? throw new InvalidDataException() : bytes;
    }
}
