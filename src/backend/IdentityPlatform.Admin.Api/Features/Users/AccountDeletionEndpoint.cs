using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reviews, admits and reconciles controlled deletion using the original bearer and a stable subject-owned status route.</summary>
internal static class AccountDeletionEndpoint
{
    private const string Separator = "/", ReplayHeader = "Idempotency-Key";

    /// <summary>Reads only a deletion-specific review or a durable status under the same independent current grant.</summary>
    internal static Task ReadAsync(HttpContext http, string id, bool job) => RunAsync(http, async (budget, clock) =>
    {
        await RequireAsync(http, id, HttpMethods.Get, job ? AccountDeletionRules.JobSuffix : AccountDeletionRules.ReviewSuffix);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        if (job)
        {
            var retention = http.RequestServices.GetRequiredService<IOptions<AccountDeletionRetention>>().Value;
            var view = await UserProfileReader.ReadAsync(factory, identity, id, profile, clock, (db, actor, subject, expiry, token) =>
                DeletionTarget.StatusAsync(db, actor, subject, expiry, clock.GetUtcNow(), retention, token), budget.Token, ApiReadResource.AccountDeletion);
            if (!view.Details.IsValid(id) || !UserProfileVersion.IsCanonical(view.Version))
            {
                throw new InvalidDataException();
            }
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, StatusCodes.Status200OK, view.Version, budget, () => view.Details.ExpiresAt > clock.GetUtcNow());
            return;
        }
        var review = await UserProfileReader.ReadAsync(factory, identity, id, profile, clock, DeletionTarget.ReadAsync, budget.Token, ApiReadResource.AccountDeletion);
        if (!review.Details.IsValid(id) || !UserProfileVersion.IsCanonical(review.Version))
        {
            throw new InvalidDataException();
        }
        await ApplicationHttpBoundary.PublishAsync(http, review.Details, StatusCodes.Status200OK, review.Version, budget, () => review.Details.ExpiresAt > clock.GetUtcNow());
    });

    /// <summary>Admits only the original reviewed DELETE or a conditional resume of the job currently assigned to this subject.</summary>
    internal static Task WriteAsync(HttpContext http, string id, bool resume) => RunAsync(http, async (budget, clock) =>
    {
        var method = resume ? HttpMethods.Post : HttpMethods.Delete;
        var suffix = resume ? AccountDeletionRules.JobSuffix + AccountDeletionRules.ResumeSuffix : string.Empty;
        var version = await RequireAsync(http, id, method, suffix);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        Action<AccountDeletionStatus> validate = result => RequireJob(id, result);
        var (job, expiry) = resume
            ? await UserProfileOperation.ExecuteAsync<DeletionResumeIntent, AccountDeletionStatus>(factory, identity, new(id, version!), profile, clock, budget, DeletionWriter.ResumeAsync, validate)
            : await UserProfileOperation.ExecuteAsync<DeletionIntent, AccountDeletionStatus>(factory, identity, new(id, version!), profile, clock, budget, DeletionWriter.StageAsync, validate);
        var deadline = job.ExpiresAt < expiry ? job.ExpiresAt : expiry;
        var receipt = new AccountDeletionReceipt(job.JobId, AccountDeletionRules.StatusPath(id, browser: false), deadline);
        http.Response.Headers.Location = receipt.StatusUrl;
        await ApplicationHttpBoundary.PublishAsync(http, receipt, StatusCodes.Status202Accepted, null, budget, () => deadline > clock.GetUtcNow());
    });

    /// <summary>Rejects any inconsistent staged receipt before the owned transaction may commit.</summary>
    private static void RequireJob(string id, AccountDeletionStatus job)
    {
        if (!job.IsValid(id))
        {
            throw new InvalidDataException();
        }
    }

    /// <summary>Requires canonical HTTPS, the fixed method, no body or idempotency key, and one strong conditional header for writes.</summary>
    private static async Task<string?> RequireAsync(HttpContext http, string id, string method, string suffix)
    {
        if (!UserProfileRules.IsId(id) || !ApplicationHttpBoundary.Exact(http, UserDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(id) + suffix, escapedSegment: true) ||
            http.Request.Method != method || http.Request.Headers.ContainsKey(HeaderNames.ContentType) || http.Request.Headers.ContainsKey(ReplayHeader) ||
            http.Features.Get<IFormFeature>() is not null)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        await ApiReadRequest.RequireEmptyAsync(http);
        return ApplicationMutationInput.ReadVersion(http, method != HttpMethods.Get, UserProfileVersion.IsCanonical, StatusCodes.Status412PreconditionFailed);
    }

    /// <summary>Keeps native domain outcomes and authorized publication under the common management time and no-store boundary.</summary>
    private static Task RunAsync(HttpContext http, Func<ApplicationReadBudget, TimeProvider, Task> handler) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        try
        {
            await handler(budget, clock);
        }
        catch (UserProfileRejected rejected)
        {
            throw new ApplicationHttpRejected(UserProfileEndpoint.Status(rejected.Failure));
        }
    }, AccountDeletionProblems.Title);
}
