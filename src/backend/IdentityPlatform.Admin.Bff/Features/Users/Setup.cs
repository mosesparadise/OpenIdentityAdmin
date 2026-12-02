using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Composes the authorized, cookie-only user directory at the supported management version.</summary>
internal static class Setup
{
    private const string ListUsers = "ListBrowserUsers";
    private const string Summary = "Search users through the current browser session";

    /// <summary>Maps the single read operation and its safe, finite success and error responses.</summary>
    internal static IEndpointRouteBuilder MapUsersProxy(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(UserDirectoryRules.Collection, (Func<HttpContext, Task>)UserDirectoryProxy.HandleAsync)
            .WithName(ListUsers).WithSummary(Summary).Produces<UserPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
