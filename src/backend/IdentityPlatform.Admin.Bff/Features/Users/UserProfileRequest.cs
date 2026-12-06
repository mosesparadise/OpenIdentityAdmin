using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Retains only a validated target, profile and optional strong precondition for a single management request.</summary>
internal sealed class UserProfileRequest
{
    private const string Separator = "/";
    internal const string Json = "application/json";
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
        IdentityWriteRequest.RequireTarget(http, expected, UserDirectoryRules.BrowserPath + Segment(id));
        var request = http.Request;
        var version = ReadVersion(request, expected == HttpMethod.Put);
        if (expected == HttpMethod.Get)
        {
            await IdentityWriteRequest.RequireEmptyAsync(http);
            return new(expected, id, null, version);
        }
        var input = await IdentityWriteRequest.BodyAsync<UserProfileInput>(http, UserProfileRules.IsValid);
        return new(expected, id, input, version);
    }

    /// <summary>Accepts token acquisition only on its literal bodyless route at the configured origin.</summary>
    internal static Task TokenAsync(HttpContext http, string prefix = "")
    {
        IdentityWriteRequest.RequireTarget(http, HttpMethod.Get, UserDirectoryRules.BrowserPath + prefix + Antiforgery);
        ReadVersion(http.Request, required: false);
        return IdentityWriteRequest.RequireEmptyAsync(http);
    }

    /// <summary>Encodes an opaque account ID as one canonical route segment.</summary>
    private static string Segment(string? value) => value is null ? string.Empty : Separator + Uri.EscapeDataString(value);

    /// <summary>Requires one exact strong tag only on updates and separates missing and malformed preconditions.</summary>
    internal static string? ReadVersion(HttpRequest request, bool required)
    {
        var values = request.Headers.IfMatch;
        if (!required)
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
