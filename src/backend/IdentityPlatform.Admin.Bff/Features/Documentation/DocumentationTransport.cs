using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Documentation;
using IdentityPlatform.Management.Documentation;

namespace IdentityPlatform.Admin.Bff.Features.Documentation;

/// <summary>Retrieves one current permission-filtered Admin document from the configured management API.</summary>
internal static class DocumentationTransport
{
    private const string JsonType = "application/json";
    private const string Bearer = "Bearer";
    private const string OpenApi = "openapi";
    private const string Paths = "paths";
    private const string Info = "info";
    private const string Version = "version";
    private const string Major = "1";
    private const string Servers = "servers";
    private const string Url = "url";
    private const string SameOrigin = "/";
    private const string Baseline = "3.1.0";
    private const string Current = "3.1.1";
    private const string ManagementPrefix = "/api/v1/";

    /// <summary>Forwards only the original server credential and JSON accept header; caller URLs, cookies and selectors never enter the backchannel.</summary>
    internal static async Task<DocumentationResult> ReadAsync(HttpClient client, Uri destination, BrowserAccessCredential access, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(destination, ProtectedDocumentEndpoint.AdminPath));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access.Value);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonType));
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new ApplicationProxyRejected((int)response.StatusCode);
        }
        if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentType?.MediaType != JsonType ||
            response.Content.Headers.ContentEncoding.Count != 0 || response.Content.Headers.ContentLength > ApplicationProjection.MaximumResponseBytes ||
            !response.Headers.TryGetValues(DocumentationDocument.ExpiryHeader, out var values) || values.ToArray() is not [var value] ||
            !long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            value != seconds.ToString(CultureInfo.InvariantCulture) || seconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            throw new InvalidDataException();
        }
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        var bytes = await ApplicationJson.ReadAsync(stream, ApplicationProjection.MaximumResponseBytes, token);
        if (response.Content.Headers.ContentLength is { } length && length != bytes.Length)
        {
            throw new InvalidDataException();
        }
        var sourceExpiry = DateTimeOffset.FromUnixTimeSeconds(seconds);
        var effectiveExpiry = sourceExpiry < access.ExpiresAt ? sourceExpiry : access.ExpiresAt;
        return new(Parse(bytes, destination), effectiveExpiry);
    }

    /// <summary>Requires a relative native API server and rebases only its validated root onto the configured downstream origin for browser readers.</summary>
    private static JsonObject Parse(byte[] bytes, Uri destination)
    {
        var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
        if (JsonNode.Parse(bytes, documentOptions: options) is not JsonObject source ||
            source[OpenApi]?.GetValue<string>() is not (Baseline or Current) ||
            source[Info]?[Version]?.GetValue<string>() != Major ||
            source[Servers] is not JsonArray { Count: 1 } servers || servers[0]?[Url]?.GetValue<string>() != SameOrigin ||
            source[Paths] is not JsonObject paths || paths.Any(pair => !pair.Key.StartsWith(ManagementPrefix, StringComparison.Ordinal)))
        {
            throw new InvalidDataException();
        }
        servers[0]![Url] = new Uri(destination, SameOrigin).AbsoluteUri;
        return source;
    }

    /// <summary>Checks the size of the filtered representation before publishing any bytes.</summary>
    internal static byte[] Serialize(JsonObject document)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document);
        return bytes.Length <= ApplicationProjection.MaximumResponseBytes ? bytes : throw new InvalidDataException();
    }
}

/// <summary>Carries only the current filtered Admin contract and its original source deadline.</summary>
internal sealed class DocumentationResult(JsonObject admin, DateTimeOffset expiresAt)
{
    internal DateTimeOffset ExpiresAt => expiresAt;

    /// <summary>Projects the local authoritative document using only permissions proved by visible upstream operations.</summary>
    internal byte[] Project(JsonObject? browserDocument)
    {
        var grants = PermissionContract.VisiblePermissions(admin);
        return DocumentationTransport.Serialize(PermissionContract.Create(browserDocument ?? admin, grants));
    }
}
