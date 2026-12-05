using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Retains only a validated target, profile and optional strong precondition for a single management request.</summary>
internal sealed class UserProfileRequest
{
    private const int HttpsPort = 443;
    private const string Separator = "/";
    internal const string Json = "application/json";
    private const string JsonUtf8 = "application/json; charset=utf-8";
    internal const string Antiforgery = "/antiforgery/token";
    internal HttpMethod Method
    {
        get;
    }
    internal string? Id
    {
        get;
    }
    internal UserProfileInput? Input
    {
        get;
    }
    internal string? Version
    {
        get;
    }
    internal string ApiPath => UserDirectoryRules.ApiPath + Segment(Id);

    /// <summary>Freezes the finite data obtained by the validated browser route.</summary>
    private UserProfileRequest(HttpMethod method, string? id, UserProfileInput? input, string? version) =>
        (Method, Id, Input, Version) = (method, id, input, version);

    /// <summary>Requires the exact method, target and browser origin before parsing a bounded, complete profile.</summary>
    internal static async Task<UserProfileRequest> ReadAsync(HttpContext http, HttpMethod expected, string? id)
    {
        if (expected != HttpMethod.Get && expected != HttpMethod.Post && expected != HttpMethod.Put ||
            (expected == HttpMethod.Post ? id is not null : !UserProfileRules.IsId(id)))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        RequireTarget(http, expected, UserDirectoryRules.BrowserPath + Segment(id));
        var request = http.Request;
        var version = ReadVersion(request, expected);
        if (expected == HttpMethod.Get)
        {
            await RequireEmptyAsync(http);
            return new(expected, id, null, version);
        }
        if (request.ContentType is not (Json or JsonUtf8) || request.ContentLength is < 0 or > UserProfileRules.MaximumRequestBytes ||
            request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader] is not { Count: 1 } proof ||
            proof[0] is not { Length: > 0 and <= BrowserRequestPolicy.ValueLength })
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        try
        {
            var bytes = await ApplicationJson.ReadAsync(request.Body, UserProfileRules.MaximumRequestBytes, http.RequestAborted);
            var input = ApplicationJson.Parse<UserProfileInput>(bytes);
            if (request.ContentLength is { } length && length != bytes.Length || !UserProfileRules.IsValid(input))
            {
                throw new InvalidDataException();
            }
            return new(expected, id, input, version);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Accepts token acquisition only on its literal bodyless route at the configured origin.</summary>
    internal static Task TokenAsync(HttpContext http)
    {
        RequireTarget(http, HttpMethod.Get, UserDirectoryRules.BrowserPath + Antiforgery);
        ReadVersion(http.Request, HttpMethod.Get);
        return RequireEmptyAsync(http);
    }

    /// <summary>Encodes an opaque account ID as one canonical route segment.</summary>
    private static string Segment(string? value) => value is null ? string.Empty : Separator + Uri.EscapeDataString(value);

    /// <summary>Compares the original host, method and raw path and rejects unreviewed framing for reads and writes.</summary>
    private static void RequireTarget(HttpContext http, HttpMethod expected, string path)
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
    private static async Task RequireEmptyAsync(HttpContext http)
    {
        if (http.Request.Headers.ContainsKey(BrowserRequestPolicy.JsonAntiforgeryHeader) || http.Request.ContentLength is not (null or 0) ||
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true || !await BrowserLoginRequest.EmptyAsync(http))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Requires one exact strong tag only on updates and separates missing and malformed preconditions.</summary>
    private static string? ReadVersion(HttpRequest request, HttpMethod method)
    {
        var values = request.Headers.IfMatch;
        if (method != HttpMethod.Put)
        {
            return values.Count == 0 ? null : throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        if (values.Count == 0)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status428PreconditionRequired);
        }
        return values.Count == 1 && UserProfileVersion.IsCanonical(values[0]) ? values[0] : throw new ApplicationProxyRejected(StatusCodes.Status412PreconditionFailed);
    }
}
