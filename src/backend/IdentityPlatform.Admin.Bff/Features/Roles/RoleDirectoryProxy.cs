using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Publishes a finite role directory page to the same authenticated browser generation that requested it.</summary>
internal static class RoleDirectoryProxy
{
    private const string Invalid = "Invalid role directory query.";
    private const string SignIn = "Sign in to view roles.";
    private const string Forbidden = "Role directory access is forbidden.";
    private const string Unavailable = "The role directory is unavailable.";

    /// <summary>Reads the fixed collection and narrows its lifetime to the same authenticated browser generation.</summary>
    internal static Task HandleAsync(HttpContext http) => DirectoryProxy.ReadAsync(http, RoleDirectoryRules.BrowserPath,
        (transport, access, query, token) => transport.ReadRolesAsync(access, query, token),
        (page, expiry) => page with { ExpiresAt = expiry }, Title);

    /// <summary>Maps finite failure statuses to fixed messages without exposing a query, role name or upstream body.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
