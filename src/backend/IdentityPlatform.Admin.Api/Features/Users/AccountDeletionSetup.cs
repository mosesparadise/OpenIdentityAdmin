using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Registers current-authority account reviews, bodyless conditional writes and stable job reads with their finite outcomes.</summary>
internal static class AccountDeletionSetup
{
    private const string Subject = UserDirectoryRules.Collection + "/{id}";
    private const string Review = "GetAccountDeletionReview", Delete = "DeleteAccount", Status = "GetAccountDeletionStatus", Resume = "ResumeAccountDeletion";
    private const string ReviewSummary = "Review permanent deletion of an ordinary account";
    private const string DeleteSummary = "Block account access and accept its deletion job";
    private const string StatusSummary = "Read the current state of an account deletion job";
    private const string ResumeSummary = "Resume cleanup of the same blocked account";

    /// <summary>Uses the shared versioned management group without adding any alternate unversioned routes.</summary>
    internal static void MapAccountDeletion(this RouteGroupBuilder group)
    {
        var review = group.MapGet(Subject + AccountDeletionRules.ReviewSuffix, (HttpContext http, string id) => AccountDeletionEndpoint.ReadAsync(http, id, job: false))
            .WithName(Review).WithSummary(ReviewSummary).Produces<AccountStatus>().ProducesProblem(StatusCodes.Status409Conflict);
        var status = group.MapGet(Subject + AccountDeletionRules.JobSuffix, (HttpContext http, string id) => AccountDeletionEndpoint.ReadAsync(http, id, job: true))
            .WithName(Status).WithSummary(StatusSummary).Produces<AccountDeletionStatus>();
        var delete = group.MapDelete(Subject, (HttpContext http, string id) => AccountDeletionEndpoint.WriteAsync(http, id, resume: false))
            .WithName(Delete).WithSummary(DeleteSummary);
        var resume = group.MapPost(Subject + AccountDeletionRules.JobSuffix + AccountDeletionRules.ResumeSuffix, (HttpContext http, string id) => AccountDeletionEndpoint.WriteAsync(http, id, resume: true))
            .WithName(Resume).WithSummary(ResumeSummary);
        foreach (var write in new[] { delete, resume })
        {
            write.Produces<AccountDeletionReceipt>(StatusCodes.Status202Accepted).ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        }
        foreach (var operation in new[] { review, status, delete, resume })
        {
            operation.ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
