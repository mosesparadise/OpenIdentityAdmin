using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Roles;

namespace IdentityPlatform.Admin.Bff.Features.Roles;

/// <summary>Maps the versioned persisted role directory on the enabled management surface.</summary>
internal static class Setup
{
    private const string JsonType = "application/json";
    private const string Create = "CreateBrowserRole";
    private const string Token = "GetBrowserRoleAntiforgery";
    private const string CreateSummary = "Create an empty custom Identity role";
    private const string Operation = "ListBrowserRoles";
    private const string Summary = "List roles by normalized name prefix";

    /// <summary>Registers the directory and custom-role creation with their finite result shapes.</summary>
    internal static IEndpointRouteBuilder MapRolesProxy(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapManagementGroup();
        group.MapGet(RoleDirectoryRules.Collection, (Func<HttpContext, Task>)RoleDirectoryProxy.HandleAsync)
            .WithName(Operation).WithSummary(Summary).Produces<RolePage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapGet(RoleDirectoryRules.Collection + RoleCreationProxy.ProofPath, (Func<HttpContext, Task>)RoleCreationProxy.TokenAsync)
            .WithName(Token).Produces<RoleAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapPost(RoleDirectoryRules.Collection, (Func<HttpContext, Task>)RoleCreationProxy.HandleAsync)
            .WithName(Create).WithSummary(CreateSummary).Accepts<RoleCreation>(JsonType).Produces<CreatedRole>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
