using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Admin.Bff.Features.Users;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Retains one exact reviewed role and optional permission preparation without accepting issuer credentials.</summary>
internal sealed record RolePermissionRequest(string Id, RolePermissionChange? Change, string? Version)
{
    private const string Separator = "/";
    internal string ApiPath => RoleDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(Id) + RolePermissionRules.Suffix;

    /// <summary>Admits only the literal same-origin read or conditional PUT with a bounded closed permission selection.</summary>
    internal static async Task<RolePermissionRequest> ReadAsync(HttpContext http, string id)
    {
        if (!RolePermissionRules.IsId(id))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var write = HttpMethods.IsPut(http.Request.Method);
        var path = RoleDirectoryRules.BrowserPath + Separator + Uri.EscapeDataString(id) + RolePermissionRules.Suffix;
        IdentityWriteRequest.RequireTarget(http, write ? HttpMethod.Put : HttpMethod.Get, path);
        var version = UserProfileRequest.ReadVersion(http.Request, write);
        if (write)
        {
            return new(id, await IdentityWriteRequest.BodyAsync<RolePermissionChange>(http, input => input.IsValid()), version);
        }
        await IdentityWriteRequest.RequireEmptyAsync(http);
        return new(id, null, version);
    }

    /// <summary>Requires the sole bodyless proof route and rejects conditions or aliases on token acquisition.</summary>
    internal static Task ProofAsync(HttpContext http)
    {
        IdentityWriteRequest.RequireTarget(http, HttpMethod.Get, RoleDirectoryRules.BrowserPath + RolePermissionRules.Suffix + RoleCreationProxy.ProofPath);
        UserProfileRequest.ReadVersion(http.Request, required: false);
        return IdentityWriteRequest.RequireEmptyAsync(http);
    }
}
