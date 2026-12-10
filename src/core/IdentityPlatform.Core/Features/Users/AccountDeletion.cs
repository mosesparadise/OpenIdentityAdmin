using System.ComponentModel.DataAnnotations;
using System.Net;
using IdentityPlatform.Core.Features.Identity.Permissions;

namespace IdentityPlatform.Core.Features.Users;

/// <summary>Identifies the accepted subject-bound operation and its fixed status resource until the current read authority expires.</summary>
/// <example><code>if (receipt.IsValid(subjectId, browser: true)) ShowStatus(receipt.StatusUrl);</code></example>
public sealed record AccountDeletionReceipt([property: MinLength(AccountDeletionRules.JobIdLength), MaxLength(AccountDeletionRules.JobIdLength)] string JobId,
    [property: MinLength(1), MaxLength(AccountDeletionRules.PathLength)] string StatusUrl, DateTimeOffset ExpiresAt)
{
    /// <summary>Checks the opaque job ID and reconstructs the exact relative URL from the requested subject and API surface.</summary>
    /// <example><code>bool valid = receipt.IsValid(requestedId, browser: false) &amp;&amp; receipt.ExpiresAt &gt; clock.GetUtcNow();</code></example>
    public bool IsValid(string id, bool browser) => AccountDeletionRules.IsJobId(JobId) && UserProfileRules.IsId(id) &&
        StatusUrl == AccountDeletionRules.StatusPath(id, browser) && AccountDeletionRules.IsDeadline(ExpiresAt);
}

/// <summary>Returns the public state of one durable job, including after the account's profile and credentials have been removed.</summary>
/// <example><code>var finished = status.IsValid(subjectId) &amp;&amp; status.State == AccountDeletionRules.Completed;</code></example>
public sealed record AccountDeletionStatus([property: MinLength(AccountDeletionRules.JobIdLength), MaxLength(AccountDeletionRules.JobIdLength)] string JobId,
    [property: MinLength(1), MaxLength(UserDirectoryRules.IdLength)] string UserId, string State, DateTimeOffset ExpiresAt)
{
    /// <summary>Requires the exact opaque subject, canonical job ID, finite committed state and a UTC publication deadline.</summary>
    /// <example><code>bool current = status.IsValid(requestedId) &amp;&amp; status.ExpiresAt &gt; clock.GetUtcNow();</code></example>
    public bool IsValid(string id) => UserProfileRules.IsId(id) && UserId == id && AccountDeletionRules.IsJobId(JobId) &&
        State is AccountDeletionRules.Pending or AccountDeletionRules.Completed or AccountDeletionRules.InterventionRequired && AccountDeletionRules.IsDeadline(ExpiresAt);
}

/// <summary>Defines the ordinary-account deletion permission, fixed subject-owned routes and public job states.</summary>
/// <example><code>string statusUrl = AccountDeletionRules.StatusPath(subjectId, browser: true);</code></example>
public static class AccountDeletionRules
{
    public const string Permission = AdministratorPermissions.DeleteUsers;
    public const string ReviewSuffix = "/deletion", JobSuffix = "/deletion-job", ResumeSuffix = "/resume";
    public const string Pending = "pending", Completed = "completed", InterventionRequired = "intervention-required";
    public const int JobIdLength = 32, PathLength = 4096;
    private const string JobIdFormat = "N";
    private const string Separator = "/", InvalidId = "A canonical account identifier is required.";

    /// <summary>Forms a canonical same-surface status location for an already validated native subject.</summary>
    /// <example><code>var target = AccountDeletionRules.StatusPath("sample-subject", browser: false);</code></example>
    public static string StatusPath(string id, bool browser) => UserProfileRules.IsId(id)
        ? (browser ? UserDirectoryRules.BrowserPath : UserDirectoryRules.ApiPath) + Separator + Uri.EscapeDataString(id) + JobSuffix
        : throw new ArgumentException(InvalidId, nameof(id));

    /// <summary>Accepts only the exact lowercase representation of a nonempty durable job identifier.</summary>
    /// <example><code>bool canonical = AccountDeletionRules.IsJobId(receipt.JobId);</code></example>
    public static bool IsJobId(string? value) => value is { Length: JobIdLength } && Guid.TryParseExact(value, JobIdFormat, out var id) &&
        id != Guid.Empty && id.ToString(JobIdFormat) == value;

    /// <summary>Requires a positive UTC response deadline independently of the receiving process's current clock.</summary>
    internal static bool IsDeadline(DateTimeOffset value) => value.Offset == TimeSpan.Zero && value > DateTimeOffset.UnixEpoch;
}

/// <summary>Maps finite admission and job failures to public messages without repeating user, credential or provider data.</summary>
/// <example><code>var title = AccountDeletionProblems.Title(412);</code></example>
public static class AccountDeletionProblems
{
    private const string Invalid = "Invalid account deletion request.";
    private const string SignIn = "Sign in to manage account deletion.";
    private const string Forbidden = "Account deletion access is restricted.";
    private const string Missing = "The requested account or deletion job could not be found.";
    private const string Conflict = "The account or deletion job is unavailable for this action.";
    private const string Stale = "Reload and review the current account or deletion job.";
    private const string Unavailable = "Account deletion could not be confirmed. Check the deletion job before continuing.";

    /// <summary>Returns a fixed Problem Details title for each documented status.</summary>
    /// <example><code>string title = AccountDeletionProblems.Title(409);</code></example>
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
