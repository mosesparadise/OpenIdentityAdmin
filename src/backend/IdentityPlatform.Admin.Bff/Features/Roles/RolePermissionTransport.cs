using System.Net;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Admin.Bff.Features.Users;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Sends one permission request to the fixed API and accepts only its bounded review or pending-command response.</summary>
internal static class RolePermissionTransport
{
    /// <summary>Forwards the protected credential and original version without cookies, redirects, retries or caller-selected destinations.</summary>
    internal static async Task<RolePermissionResult> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access,
        RolePermissionRequest input, CancellationToken token)
    {
        var prepare = input.Change is not null;
        using var request = AccountTransport.Request(prepare ? HttpMethod.Put : HttpMethod.Get, target, input.ApiPath, access, input.Change, input.Version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound ||
            prepare && response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (prepare)
        {
            return new(null, await PendingAsync(response, token), null);
        }
        var (review, version) = await AccountTransport.ReadAsync<RolePermissionReview>(response, HttpStatusCode.OK, token);
        if (!review.IsValid(input.Id) || review.ExpiresAt.Offset != TimeSpan.Zero)
        {
            throw new InvalidDataException();
        }
        return new(review, null, version);
    }

    /// <summary>Rejects success substitutions, redirect/version headers, invalid framing and noncanonical pending handles.</summary>
    private static async Task<RolePermissionPending> PendingAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (response.StatusCode != HttpStatusCode.Accepted || response.Headers.Contains(HeaderNames.Location) || response.Headers.Contains(HeaderNames.ETag) ||
            response.Content.Headers.ContentType?.MediaType != IdentityWriteRequest.Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        var pending = ApplicationJson.Parse<RolePermissionPending>(bytes);
        if (response.Content.Headers.ContentLength is { } length && bytes.Length != length || !pending.IsValid())
        {
            throw new InvalidDataException();
        }
        return pending;
    }
}

/// <summary>Separates an authorized review from a pending preparation so only the corresponding response can be published.</summary>
internal sealed record RolePermissionResult(RolePermissionReview? Review, RolePermissionPending? Pending, string? Version);
