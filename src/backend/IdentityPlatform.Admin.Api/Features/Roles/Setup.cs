using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Maps the versioned persisted role directory on the enabled management surface.</summary>
internal static class Setup
{
    private const string Review = "GetRolePermissions", Prepare = "PrepareRolePermissionChange";
    private const string ReviewSummary = "Review the allowed and current specialist role permissions";
    private const string PrepareSummary = "Prepare one specialist role permission change for issuer confirmation";
    private const string JsonType = "application/json";
    private const string Create = "CreateRole";
    private const string CreateSummary = "Create an empty custom Identity role";
    private const string Operation = "ListRoles";
    private const string Summary = "List roles by normalized name prefix";

    /// <summary>Registers the directory and custom-role creation with their finite result shapes.</summary>
    internal static IEndpointRouteBuilder MapRoles(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapManagementGroup();
        group.MapGet(RoleDirectoryRules.Collection, (Func<HttpContext, Task>)RoleDirectoryEndpoint.HandleAsync)
            .WithName(Operation).WithSummary(Summary).Produces<RolePage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost(RoleDirectoryRules.Collection, (Func<HttpContext, Task>)RoleCreationEndpoint.HandleAsync)
            .WithName(Create).WithSummary(CreateSummary).Accepts<RoleCreation>(JsonType).Produces<CreatedRole>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapGet(RolePermissionRules.Route, RolePermissionEndpoint.ReadAsync)
            .WithName(Review).WithSummary(ReviewSummary).Produces<RolePermissionReview>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPut(RolePermissionRules.Route, RolePermissionEndpoint.PrepareAsync)
            .WithName(Prepare).WithSummary(PrepareSummary).Accepts<RolePermissionChange>(JsonType).Produces<RolePermissionPending>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
