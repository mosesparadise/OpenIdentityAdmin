using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Maps the versioned persisted role directory on the enabled management surface.</summary>
internal static class Setup
{
    private const string Operation = "ListRoles";
    private const string Summary = "List roles by normalized name prefix";

    /// <summary>Registers the read-only operation and its finite response and failure shapes.</summary>
    internal static IEndpointRouteBuilder MapRoles(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(RoleDirectoryRules.Collection, (Func<HttpContext, Task>)RoleDirectoryEndpoint.HandleAsync)
            .WithName(Operation).WithSummary(Summary).Produces<RolePage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
