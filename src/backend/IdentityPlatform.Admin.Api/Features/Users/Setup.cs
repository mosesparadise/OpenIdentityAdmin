using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Registers the versioned user directory within the explicitly enabled management surface.</summary>
internal static class Setup
{
    private const string Operation = "ListUsers";
    private const string Summary = "List users by normalized username prefix.";

    /// <summary>Maps the read-only collection with its finite projection and independently verified bearer authority.</summary>
    internal static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(UserDirectoryRules.Collection, (Func<HttpContext, Task>)UserDirectoryEndpoint.HandleAsync)
            .WithName(Operation).WithSummary(Summary).Produces<UserPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
