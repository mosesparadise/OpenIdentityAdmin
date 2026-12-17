using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Directories;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Core.Features.Access;

/// <summary>Confirms the exact reviewed subject snapshot or the version of one stopped job. Send a fresh UUID Idempotency-Key for each decision.</summary>
/// <example><code>var request = new SubjectRevocation(review.Subject, review.Version, "security-review", true, null);</code></example>
public sealed record SubjectRevocation(string Subject, string Version, string Reason, bool Confirmed, Guid? ResumeJobId)
{
    /// <summary>Disallow machine subjects, arbitrary audit text, missing confirmation and malformed versions.</summary>
    internal bool Valid() => SubjectQuery.Human(Subject) && ApplicationVersion.IsCanonical(Version) &&
        new RevokeAccess(Reason, Confirmed).Valid() && ResumeJobId != Guid.Empty;
}

/// <summary>Reports authoritative committed grant counts without token, session or approval identifiers.</summary>
/// <example><code>var progress = new SubjectProgress(jobId, "queued", "none", 0, 3, version, statusUrl);</code></example>
public sealed record SubjectProgress(Guid Id, string State, string Failure, int Processed, int Total, string Version, string StatusUrl)
{
    /// <summary>Returns the fixed versioned status path for a durable job.</summary>
    /// <example><code>var path = SubjectProgress.Link(job.Id, browser: true);</code></example>
    public static string Link(Guid id, bool browser) => new SubjectQuery(null, id).Path(browser);
}

/// <summary>Reviews the current decision set and the requested or latest job. A new decision uses Version and recovery uses Job.Version.</summary>
/// <example><code>var review = new SubjectReview(subject, version, 3, progress, deadline);</code></example>
public sealed record SubjectReview(string Subject, string Version, int GrantCount, SubjectProgress? Job, DateTimeOffset ExpiresAt) : IDirectoryObservation;

/// <summary>Accepts exactly one canonical subject or durable job identifier on both management surfaces.</summary>
internal sealed record SubjectQuery(string? Subject, Guid? JobId)
{
    internal const string Route = "/subject-revocations", User = "user", Job = "jobId";
    internal const string Queued = "queued", Processing = "processing", Stopped = "stopped", Completed = "succeeded";
    internal const string None = "none", Authority = "authority", Storage = "storage", Clock = "clock", Target = "target";
    internal const int MaximumGrants = 2000;

    /// <summary>Permits only exact account identifiers, without trimming aliases or accepting reserved service identities.</summary>
    internal static bool Human(string? value) => value is not null && value == value.Trim() &&
        ApplicationEditorRules.IsText(value, UserDirectoryRules.IdLength) && !MachineClientRules.IsMachineSubject(value);

    /// <summary>Rejects duplicate and mixed selectors before dispatch.</summary>
    internal static SubjectQuery? Parse(IEnumerable<KeyValuePair<string, string[]>> query) =>
        query.ToArray() is [{ Key: var key, Value: [var value] }] ? key switch
        {
            User when Human(value) => new(value, null),
            Job when GrantRevocationRules.TryKey(value, out var id) => new(null, id),
            _ => null
        } : null;

    /// <summary>Builds only a fixed same-origin status destination or escaped account review path.</summary>
    internal string Path(bool browser) => (browser ? AccessRoutes.Browser : AccessRoutes.Api) + Route + '?' +
        (JobId is { } id ? Job + '=' + id : User + '=' + Uri.EscapeDataString(Subject!));
}
