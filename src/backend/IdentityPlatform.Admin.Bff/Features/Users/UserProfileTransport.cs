using System.Net;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Sends one explicitly selected management operation with the server credential and validates its complete response.</summary>
internal static class UserProfileTransport
{
    /// <summary>Uses the fixed redirect-free client and emits only code-owned paths, headers and finite profile data.</summary>
    internal static async Task<UserProfileResponse> SendAsync(HttpClient client, Uri target,
        BrowserAccessCredential access, UserProfileRequest input, CancellationToken token)
    {
        using var request = AccountTransport.Request(input.Method, target, input.ApiPath, access, input.Input, input.Version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        return await ReadAsync(response, input, token);
    }

    /// <summary>Requires a finite status, a single canonical ETag and complete JSON matching the submitted profile and target.</summary>
    private static async Task<UserProfileResponse> ReadAsync(HttpResponseMessage response, UserProfileRequest input, CancellationToken token)
    {
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.Conflict ||
            input.Method != HttpMethod.Post && response.StatusCode == HttpStatusCode.NotFound ||
            input.Method == HttpMethod.Put && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            return new((int)response.StatusCode);
        }
        var (details, tag) = await AccountTransport.ReadAsync<UserProfileDetails>(response,
            input.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK, token);
        if (!UserProfileRules.IsValid(details) || details.ExpiresAt.Offset != TimeSpan.Zero || input.Id is not null && details.Id != input.Id ||
            input.Input is { } submitted && (details.UserName != submitted.UserName || details.Email != submitted.Email) ||
            input.Method == HttpMethod.Post && !details.Enabled)
        {
            throw new InvalidDataException();
        }
        return new((int)response.StatusCode, details, tag);
    }
}

/// <summary>Carries a finite status and the validated profile and tag for successful operations.</summary>
internal sealed record UserProfileResponse(int Status, UserProfileDetails? Details = null, string? Version = null);
