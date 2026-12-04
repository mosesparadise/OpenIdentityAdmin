using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using HeaderNames = Microsoft.Net.Http.Headers.HeaderNames;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Sends one explicitly selected management operation with the server credential and validates its complete response.</summary>
internal static class UserProfileTransport
{
    private const string Bearer = "Bearer";

    /// <summary>Uses the fixed redirect-free client and emits only code-owned paths, headers and finite profile data.</summary>
    internal static async Task<UserProfileResponse> SendAsync(HttpClient client, Uri target,
        BrowserAccessCredential access, UserProfileRequest input, CancellationToken token)
    {
        using var request = new HttpRequestMessage(input.Method, new Uri(target, input.ApiPath));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.ParseAdd(UserProfileRequest.Json);
        if (input.Input is { } profile)
        {
            request.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(profile, ApplicationJson.Options));
            request.Content.Headers.ContentType = new MediaTypeHeaderValue(UserProfileRequest.Json);
        }
        if (input.Version is { } version)
        {
            request.Headers.IfMatch.ParseAdd(version);
        }
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        return await ReadAsync(response, input, token);
    }

    /// <summary>Requires a finite status, a single canonical ETag and complete JSON matching the submitted profile and target.</summary>
    private static async Task<UserProfileResponse> ReadAsync(HttpResponseMessage response, UserProfileRequest input, CancellationToken token)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ||
            input.Method != HttpMethod.Post && response.StatusCode == HttpStatusCode.NotFound ||
            input.Method != HttpMethod.Get && response.StatusCode == HttpStatusCode.Conflict ||
            input.Method == HttpMethod.Put && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            return new((int)response.StatusCode);
        }
        if (response.StatusCode != (input.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK) ||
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
        var details = ApplicationJson.Parse<UserProfileDetails>(bytes);
        if (!UserProfileRules.IsValid(details) || details.ExpiresAt.Offset != TimeSpan.Zero || input.Id is not null && details.Id != input.Id ||
            input.Input is { } submitted && (details.UserName != submitted.UserName || details.Email != submitted.Email) ||
            input.Method == HttpMethod.Post && !details.Enabled)
        {
            throw new InvalidDataException();
        }
        return new((int)response.StatusCode, details, tags.ToString());
    }
}

/// <summary>Carries a finite status and the validated profile and tag for successful operations.</summary>
internal sealed record UserProfileResponse(int Status, UserProfileDetails? Details = null, string? Version = null);
