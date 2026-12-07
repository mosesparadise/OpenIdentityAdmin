using System.Net;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Describes finite claim assignment failures without disclosing submitted identifiers or upstream bodies.</summary>
/// <example><code>string message = ClaimProblems.Title(409);</code></example>
public static class ClaimProblems
{
    private const string Invalid = "Invalid claim assignment request.";
    private const string SignIn = "Sign in to manage account claims.";
    private const string Forbidden = "Account claim access is restricted.";
    private const string Missing = "The user could not be found.";
    private const string Conflict = "The user cannot accept this claim assignment.";
    private const string Stale = "Reload the current account claims.";
    private const string Unavailable = "Account claims could not be confirmed.";

    /// <summary>Returns a fixed response title for each documented status.</summary>
    /// <example><code>string message = ClaimProblems.Title(412);</code></example>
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
