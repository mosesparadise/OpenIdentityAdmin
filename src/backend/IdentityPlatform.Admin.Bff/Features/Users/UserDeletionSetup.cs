using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Maps the exact deletion review, conditional admission, retained status and explicit resumption contract.</summary>
internal static class UserDeletionSetup
{
    private const string Detail = UserDirectoryRules.Collection + "/{id}";
    private const string Review = "GetBrowserAccountDeletionReview", Delete = "DeleteBrowserAccount";
    private const string Status = "GetBrowserAccountDeletionStatus", Resume = "ResumeBrowserAccountDeletion", Proof = "GetBrowserAccountDeletionAntiforgery";

    /// <summary>Keeps bodyless writes and independent proof acquisition distinct from ordinary profile updates.</summary>
    internal static void Map(RouteGroupBuilder group)
    {
        group.MapGet(UserDirectoryRules.Collection + AccountDeletionRules.ReviewSuffix + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserDeletionProxy.TokenAsync)
            .WithName(Proof).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var review = group.MapGet(Detail + AccountDeletionRules.ReviewSuffix, (HttpContext http, string id) => UserDeletionProxy.HandleAsync(http, id, UserDeletionAction.Review))
            .WithName(Review).Produces<AccountStatus>().ProducesProblem(StatusCodes.Status409Conflict);
        var status = group.MapGet(Detail + AccountDeletionRules.JobSuffix, (HttpContext http, string id) => UserDeletionProxy.HandleAsync(http, id, UserDeletionAction.Status))
            .WithName(Status).Produces<AccountDeletionStatus>();
        var delete = group.MapDelete(Detail, (HttpContext http, string id) => UserDeletionProxy.HandleAsync(http, id, UserDeletionAction.Delete)).WithName(Delete);
        var resume = group.MapPost(Detail + AccountDeletionRules.JobSuffix + AccountDeletionRules.ResumeSuffix,
            (HttpContext http, string id) => UserDeletionProxy.HandleAsync(http, id, UserDeletionAction.Resume)).WithName(Resume);
        foreach (var route in new[] { delete, resume })
        {
            route.Produces<AccountDeletionReceipt>(StatusCodes.Status202Accepted).ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        }
        foreach (var route in new[] { review, status, delete, resume })
        {
            route.ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
