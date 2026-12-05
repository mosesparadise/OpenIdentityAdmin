using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Builds and bounds versioned account requests over the fixed server-side HTTP client.</summary>
internal static class AccountTransport
{
    private const string Bearer = "Bearer";

    /// <summary>Uses only the selected operation, validated path, server credential and optional strong tag.</summary>
    internal static HttpRequestMessage Request<T>(HttpMethod method, Uri target, string path, BrowserAccessCredential access, T? body, string? tag) where T : class
    {
        var request = new HttpRequestMessage(method, new Uri(target, path));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.ParseAdd(UserProfileRequest.Json);
        if (body is { } profile)
        {
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(profile, ApplicationJson.Options));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(UserProfileRequest.Json);
        }
        if (tag is { } version)
        {
            request.Headers.IfMatch.ParseAdd(version);
        }
        return request;
    }

    /// <summary>Checks the exact success status, strong tag, framing and bounded closed JSON before returning public data.</summary>
    internal static async Task<(T Value, string Tag)> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode status, CancellationToken token)
    {
        if (response.StatusCode != status ||
            response.Content.Headers.ContentType?.MediaType != UserProfileRequest.Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes || response.Headers.Contains(HeaderNames.Location) ||
            !response.Headers.NonValidated.TryGetValues(HeaderNames.ETag, out var tags) || tags.Count != 1 || !UserProfileVersion.IsCanonical(tags.ToString()))
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        if (response.Content.Headers.ContentLength is { } length && bytes.Length != length)
        {
            throw new InvalidDataException();
        }
        return (ApplicationJson.Parse<T>(bytes), tags.ToString());
    }
}
