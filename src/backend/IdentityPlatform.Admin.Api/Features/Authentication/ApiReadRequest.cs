using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Http.Features;

namespace IdentityPlatform.Admin.Api.Features.Authentication;

/// <summary>Validates request framing and finite paging parameters before authenticated management reads.</summary>
internal static class ApiReadRequest
{
    private const string TransferEncoding = "Transfer-Encoding";
    private const string ContentEncoding = "Content-Encoding";

    /// <summary>Requires exact HTTPS GET framing and actual absence of body bytes, retaining query only for collections.</summary>
    internal static async Task RequireReadAsync(HttpContext http, string path, bool collection, bool escapedSegment = false)
    {
        var request = http.Request;
        var target = path + (collection ? request.QueryString.Value : string.Empty);
        if (!request.IsHttps || !HttpMethods.IsGet(request.Method) || !ApplicationHttpBoundary.PathMatches(http, path, escapedSegment) ||
            !collection && request.QueryString.HasValue || http.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } raw && raw != target)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        await RequireEmptyAsync(http);
    }

    /// <summary>Rejects encoded, transferred, advertised or actual body bytes for operations whose contract has no request body.</summary>
    internal static async Task RequireEmptyAsync(HttpContext http)
    {
        var request = http.Request;
        if (request.ContentLength is not (null or 0) || request.Headers.ContainsKey(TransferEncoding) || request.Headers.ContainsKey(ContentEncoding) ||
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        try
        {
            await ApplicationJson.ReadAsync(request.Body, 0, http.RequestAborted);
        }
        catch (InvalidDataException) { throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest); }
    }

    /// <summary>Uses the established finite management paging grammar without accepting duplicate or unknown query members.</summary>
    internal static ApplicationListQuery Query(HttpContext http) => http.Request.QueryString.Value?.Length > ApplicationProjection.MaximumQueryCharacters
        ? throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest)
        : ApplicationListQuery.Parse(http.Request.Query.Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray()!)))
            ?? throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
}
