using System.Net;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Access;

/// <summary>Validate the fixed status destination and publish only a local browser link.</summary>
internal static class SubjectTransport
{
    /// <summary>Read a review for the exact selector.</summary>
    internal static Task<SubjectReview> ReadAsync(HttpClient client, Uri target, BrowserAccessCredential access, SubjectQuery query, CancellationToken token) =>
        DirectoryTransport.FetchAsync(client, new Uri(target, query.Path(false)), access,
            bytes => Parse(bytes, query.Subject, query.JobId, false), token, allowMissing: true);

    /// <summary>Accept only a matching job receipt on a successful command.</summary>
    internal static async Task<SubjectReview> SubmitAsync(HttpClient client, Uri target, BrowserAccessCredential access, Guid key, SubjectRevocation input, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(target, AccessRoutes.Api + SubjectQuery.Route));
        request.Headers.Add(GrantRevocationRules.KeyHeader, key.ToString());
        var bytes = await DirectoryTransport.PostAsync(client, request, access, input, HttpStatusCode.Accepted, token);
        return Parse(bytes, input.Subject, input.ResumeJobId, true);
    }

    /// <summary>Check fields and consistent terminal progress before returning the review.</summary>
    private static SubjectReview Parse(byte[] bytes, string? subject, Guid? id, bool submitted)
    {
        var review = ApplicationJson.Parse<SubjectReview>(bytes);
        if (!SubjectQuery.Human(review.Subject) || subject is not null && review.Subject != subject ||
            review.ExpiresAt.Offset != TimeSpan.Zero || !ApplicationVersion.IsCanonical(review.Version) ||
            review.GrantCount is < 0 or > SubjectQuery.MaximumGrants ||
            id is not null && review.Job?.Id != id || submitted && review.Job is null)
        {
            throw new InvalidDataException();
        }
        if (review.Job is not { } job)
        {
            return review;
        }
        if (job.Id == Guid.Empty || !ApplicationVersion.IsCanonical(job.Version) || job.StatusUrl != SubjectProgress.Link(job.Id, false) ||
            job.Total is < 0 or > SubjectQuery.MaximumGrants || job.Processed < 0 || job.Processed > job.Total ||
            (job.State == SubjectQuery.Completed) != (job.Processed == job.Total) ||
            job.State is not (SubjectQuery.Queued or SubjectQuery.Processing or SubjectQuery.Stopped or SubjectQuery.Completed) ||
            (job.State == SubjectQuery.Stopped ? job.Failure is not (SubjectQuery.Storage or SubjectQuery.Authority or SubjectQuery.Clock or SubjectQuery.Target)
                : job.Failure != SubjectQuery.None))
        {
            throw new InvalidDataException();
        }
        return review with
        {
            Job = job with
            {
                StatusUrl = SubjectProgress.Link(job.Id, true)
            }
        };
    }
}
