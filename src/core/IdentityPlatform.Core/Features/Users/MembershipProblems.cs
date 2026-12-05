using System.Net;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Describes finite membership failures without disclosing submitted identifiers or upstream bodies.</summary>
/// <example><code>string message = MembershipProblems.Title(409);</code></example>
public static class MembershipProblems
{
    private const string Invalid = "Invalid role membership request.";
    private const string SignIn = "Sign in to manage role memberships.";
    private const string Forbidden = "Role membership access is restricted.";
    private const string Missing = "The user or role could not be found.";
    private const string Conflict = "The user or role cannot accept this assignment.";
    private const string Stale = "Reload the current role memberships.";
    private const string Unavailable = "Role membership could not be confirmed.";

    /// <summary>Returns a fixed response title for each documented status.</summary>
    /// <example><code>string message = MembershipProblems.Title(412);</code></example>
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
