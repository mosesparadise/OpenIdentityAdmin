using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Access;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Registers managed grant, token and local issuer session operations.</summary>
internal static class Setup
{
    private const string Json = "application/json", Withdraw = "RevokeAuthorization";
    private const string Grants = "ListAuthorizations", Tokens = "ListTokens", Sessions = "ListSessions";

    /// <summary>Preserves independent operation names and explicit error contracts on the enabled versioned surface.</summary>
    internal static IEndpointRouteBuilder MapAccess(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapManagementGroup();
        foreach (var (route, name) in new[] { (AccessRoutes.Grants, Grants), (AccessRoutes.Tokens, Tokens), (AccessRoutes.Sessions, Sessions) })
        {
            group.MapGet(route, (Func<HttpContext, Task>)(http => AccessEndpoint.ReadAsync(http, route)))
                .WithName(name).Produces<AccessPage>().ProducesProblem(StatusCodes.Status400BadRequest)
                .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
                .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
        const string Review = "ReviewSubjectGrants", Submit = "RevokeSubjectGrants";
        group.MapGet(SubjectQuery.Route, (Func<HttpContext, Task>)SubjectEndpoint.ReadAsync)
            .WithName(Review).Produces<SubjectReview>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost(SubjectQuery.Route, (Func<HttpContext, Task>)SubjectEndpoint.SubmitAsync)
            .WithName(Submit).Accepts<SubjectRevocation>(Json).Produces<SubjectReview>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost(AccessRoutes.Revoke, AccessEndpoint.RevokeAsync)
            .WithName(Withdraw).Accepts<RevokeAccess>(Json).Produces<RevokedAccess>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
