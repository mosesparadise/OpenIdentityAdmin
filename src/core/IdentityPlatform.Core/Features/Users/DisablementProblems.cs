using System.Net;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Describes finite account disablement failures without disclosing submitted identifiers or upstream bodies.</summary>
/// <example><code>string message = DisablementProblems.Title(409);</code></example>
public static class DisablementProblems
{
    private const string Invalid = "Invalid account disablement request.";
    private const string SignIn = "Sign in to review account disablement.";
    private const string Forbidden = "Account disablement access is restricted.";
    private const string Missing = "The account could not be found.";
    private const string Conflict = "This account is unavailable for disablement.";
    private const string Stale = "Reload and review the current account status.";
    private const string Unavailable = "Account disablement could not be confirmed.";

    /// <summary>Returns a fixed response title for each documented status.</summary>
    /// <example><code>string message = DisablementProblems.Title(412);</code></example>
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
