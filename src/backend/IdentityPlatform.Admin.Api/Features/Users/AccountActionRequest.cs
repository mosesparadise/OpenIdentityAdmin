using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Validates the canonical account action route, method, conditional header and bounded body.</summary>
internal static class AccountActionRequest
{
    private const string Separator = "/";

    /// <summary>Returns the reviewed change for a POST or validates an empty conditional-free GET.</summary>
    internal static async Task<T?> ReadAsync<T>(HttpContext http, string id, string suffix, Func<string, byte[], string, T> parse) where T : class
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var path = UserDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(id) + suffix;
        var read = HttpMethods.IsGet(http.Request.Method);
        if (read)
        {
            if (http.Request.Headers.IfMatch.Count != 0)
            {
                throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
            }
            await ApiReadRequest.RequireReadAsync(http, path, collection: false, escapedSegment: true);
        }
        return read ? null : await InputAsync(http, id, path, parse);
    }

    /// <summary>Checks version, canonical path and complete JSON before touching native Identity.</summary>
    private static async Task<T> InputAsync<T>(HttpContext http, string id, string path, Func<string, byte[], string, T> parse)
    {
        try
        {
            var (bytes, version) = await ApplicationMutationInput.ReadAsync(http, path, HttpMethods.Post, true, UserProfileVersion.IsCanonical, escapedSegment: true);
            return parse(id, bytes, version!);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }
}
