using System.Net;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Uses one fixed server-side send and validates the exact subject, job route and finite response before publication.</summary>
internal static class UserDeletionTransport
{
    /// <summary>Forwards only the protected bearer and reviewed version without cookies, redirects, request bodies or retries.</summary>
    internal static async Task<UserDeletionResult> SendAsync(HttpClient client, Uri target, BrowserAccessCredential access,
        UserDeletionRequest input, CancellationToken token)
    {
        using var request = AccountTransport.Request<object>(input.Method, target, input.ApiPath, access, null, input.Version);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound ||
            input.Action != UserDeletionAction.Status && response.StatusCode == HttpStatusCode.Conflict ||
            input.Write && response.StatusCode is HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (input.Write)
        {
            return new(await ReceiptAsync(response, input.Id, token), null);
        }
        if (input.Action == UserDeletionAction.Review)
        {
            var (review, version) = await AccountTransport.ReadAsync<AccountStatus>(response, HttpStatusCode.OK, token);
            return review.IsValid(input.Id) ? new(review, version) : throw new InvalidDataException();
        }
        var (status, tag) = await AccountTransport.ReadAsync<AccountDeletionStatus>(response, HttpStatusCode.OK, token);
        return status.IsValid(input.Id) ? new(status, tag) : throw new InvalidDataException();
    }

    /// <summary>Requires one exact native status URL and Location, no ETag, bounded closed JSON and a canonical job identity.</summary>
    private static async Task<AccountDeletionReceipt> ReceiptAsync(HttpResponseMessage response, string id, CancellationToken token)
    {
        var expected = AccountDeletionRules.StatusPath(id, browser: false);
        if (response.StatusCode != HttpStatusCode.Accepted || response.Headers.Contains(HeaderNames.ETag) ||
            !response.Headers.NonValidated.TryGetValues(HeaderNames.Location, out var locations) || locations.Count != 1 || locations.ToString() != expected ||
            response.Content.Headers.ContentType?.MediaType != UserProfileRequest.Json || response.Content.Headers.ContentEncoding.Count != 0 ||
            response.Content.Headers.ContentLength is < 0 or > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        var receipt = ApplicationJson.Parse<AccountDeletionReceipt>(bytes);
        if (response.Content.Headers.ContentLength is { } length && length != bytes.Length || !receipt.IsValid(id, browser: false))
        {
            throw new InvalidDataException();
        }
        return receipt;
    }
}

/// <summary>Keeps only validated review, status or acceptance data with its independently checked read version.</summary>
internal sealed record UserDeletionResult(object Value, string? Version)
{
    internal DateTimeOffset ExpiresAt => Value switch
    {
        AccountStatus review => review.ExpiresAt,
        AccountDeletionStatus status => status.ExpiresAt,
        AccountDeletionReceipt receipt => receipt.ExpiresAt,
        _ => throw new InvalidDataException()
    };

    /// <summary>Bounds the original response deadline and constructs the sole browser status path from the original subject.</summary>
    internal object Bound(string id, DateTimeOffset expiry) => Value switch
    {
        AccountStatus review => review with { ExpiresAt = expiry },
        AccountDeletionStatus status => status with { ExpiresAt = expiry },
        AccountDeletionReceipt receipt => receipt with { ExpiresAt = expiry, StatusUrl = AccountDeletionRules.StatusPath(id, browser: true) },
        _ => throw new InvalidDataException()
    };
}
