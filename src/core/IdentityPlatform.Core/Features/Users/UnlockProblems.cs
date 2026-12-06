using System.Net;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Describes finite account unlock failures without disclosing submitted identifiers or upstream bodies.</summary>
/// <example><code>string message = UnlockProblems.Title(409);</code></example>
public static class UnlockProblems
{
    private const string Invalid = "Invalid account unlock request.";
    private const string SignIn = "Sign in to review account unlock.";
    private const string Forbidden = "Account unlock access is restricted.";
    private const string Missing = "The account could not be found.";
    private const string Conflict = "This account is unavailable for unlock.";
    private const string Stale = "Reload and review the current account status.";
    private const string Unavailable = "Account unlock could not be confirmed.";

    /// <summary>Returns a fixed response title for each documented status.</summary>
    /// <example><code>string message = UnlockProblems.Title(412);</code></example>
    public static string Title(int status) => (HttpStatusCode)status switch
    {
        HttpStatusCode.BadRequest => Invalid,
        HttpStatusCode.Unauthorized => SignIn,
        HttpStatusCode.Forbidden => Forbidden,
        HttpStatusCode.NotFound => Missing,
        HttpStatusCode.Conflict => Conflict,
        HttpStatusCode.PreconditionFailed or HttpStatusCode.PreconditionRequired => Stale,
        _ => Unavailable
    };
}
