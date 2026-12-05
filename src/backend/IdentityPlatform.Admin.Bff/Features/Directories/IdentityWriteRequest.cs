using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Directories;

/// <summary>Admits only exact bodyless reads or finite proof-bearing JSON commands on an Identity management route.</summary>
internal static class IdentityWriteRequest
{
    private const int HttpsPort = 443;
    internal const string Json = "application/json";
    private const string JsonUtf8 = "application/json; charset=utf-8";

    /// <summary>Checks framing, proof presence and the complete input DTO before reading a server credential.</summary>
    internal static async Task<T> BodyAsync<T>(HttpContext http, Func<T, bool> valid) where T : class
    {
        var request = http.Request;
        if (request.ContentType is not (Json or JsonUtf8) || request.ContentLength is < 0 or > ApplicationEditorRules.MaximumRequestBytes ||
            request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader] is not { Count: 1 } proof ||
            proof[0] is not { Length: > 0 and <= BrowserRequestPolicy.ValueLength })
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        try
        {
            var bytes = await ApplicationJson.ReadAsync(request.Body, ApplicationEditorRules.MaximumRequestBytes, http.RequestAborted);
            var input = ApplicationJson.Parse<T>(bytes);
            if (request.ContentLength is { } length && length != bytes.Length || !valid(input))
            {
                throw new InvalidDataException();
            }
            return input;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Compares the original host, method and raw path and rejects unreviewed framing for reads and writes.</summary>
    internal static void RequireTarget(HttpContext http, HttpMethod expected, string path)
    {
        var request = http.Request;
        var client = http.RequestServices.GetRequiredService<BrowserSessionDestinations>().Client;
        if (!string.Equals(request.Host.Host, client.Host, StringComparison.OrdinalIgnoreCase) || (request.Host.Port ?? HttpsPort) != client.Port ||
            request.PathBase.HasValue || request.Method != expected.Method || !ApplicationBrowserRequest.Origin(http, expected != HttpMethod.Get) ||
            request.Path.Value != PathString.FromUriComponent(path).Value || request.QueryString.HasValue ||
            http.Features.Get<IHttpRequestFeature>()?.RawTarget is { Length: > 0 } raw && raw != path || request.Headers.ContainsKey(HeaderNames.TransferEncoding) ||
            request.Headers.ContainsKey(HeaderNames.ContentEncoding) || http.Features.Get<IFormFeature>() is not null)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Checks actual bytes and rejects proof headers on the two GET routes.</summary>
    internal static async Task RequireEmptyAsync(HttpContext http)
    {
        if (http.Request.Headers.ContainsKey(BrowserRequestPolicy.JsonAntiforgeryHeader) || http.Request.ContentLength is not (null or 0) ||
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true || !await BrowserLoginRequest.EmptyAsync(http))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }
}
