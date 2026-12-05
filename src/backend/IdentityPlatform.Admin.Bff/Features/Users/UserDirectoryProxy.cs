using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Publishes a finite user directory page to the same authenticated browser generation that requested it.</summary>
internal static class UserDirectoryProxy
{
    private const string Invalid = "Invalid user directory query.";
    private const string SignIn = "Sign in to view users.";
    private const string Forbidden = "User directory access is forbidden.";
    private const string Unavailable = "The user directory is unavailable.";

    /// <summary>Reads the fixed collection and narrows its lifetime to the same authenticated browser generation.</summary>
    internal static Task HandleAsync(HttpContext http) => DirectoryProxy.ReadAsync(http, UserDirectoryRules.BrowserPath,
        (transport, access, query, token) => transport.ReadUsersAsync(access, query, token),
        (page, expiry) => page with { ExpiresAt = expiry }, Title);

    /// <summary>Maps finite failure statuses to fixed messages without exposing a query, username or upstream body.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
