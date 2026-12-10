using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Registers the versioned user directory within the explicitly enabled management surface.</summary>
internal static class Setup
{
    private const string RecoveryPath = DetailsPath + RequestUserRecovery.Suffix, Recover = "RequestUserRecovery", ReadRecovery = "GetUserRecovery";
    private const string UnlockPath = DetailsPath + UnlockUser.Suffix, Unlock = "UnlockUser", ReadUnlock = "GetUserLockout";
    private const string DisablePath = DetailsPath + DisableUser.Suffix, Disable = "DisableUser", ReadDisable = "GetUserDisablement";
    private const string ClaimsPath = DetailsPath + UserClaimAssignments.Suffix, ReadClaims = "GetUserClaims", AssignClaim = "AssignUserClaim";
    private const string RemoveRole = "RemoveUserRole";
    private const string Operation = "ListUsers";
    private const string Summary = "List users by normalized username prefix.";

    private const string DetailsPath = UserDirectoryRules.Collection + "/{id}";
    private const string Roles = DetailsPath + UserRoleMemberships.Suffix, ReadRoles = "GetUserRoles", AssignRole = "AssignUserRole";
    private const string JsonType = "application/json";
    private const string Create = "CreateUser";
    private const string Read = "GetUserProfile";
    private const string Update = "UpdateUserProfile";
    private const string CreateSummary = "Create an ordinary user account";
    private const string ReadSummary = "Read a user profile for editing";
    private const string UpdateSummary = "Replace a user profile using its current version";

    /// <summary>Maps the read-only collection with its finite projection and independently verified bearer authority.</summary>
    internal static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(UserDirectoryRules.Collection, (Func<HttpContext, Task>)UserDirectoryEndpoint.HandleAsync)
            .WithName(Operation).WithSummary(Summary).Produces<UserPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var group = endpoints.MapManagementGroup();
        Profile(group.MapPost(UserDirectoryRules.Collection, (Func<HttpContext, Task>)UserProfileEndpoint.CreateAsync))
            .WithName(Create).WithSummary(CreateSummary).Accepts<UserProfileInput>(JsonType).Produces<UserProfileDetails>(StatusCodes.Status201Created);
        Profile(group.MapGet(DetailsPath, (Func<HttpContext, string, Task>)UserProfileEndpoint.ReadAsync))
            .WithName(Read).WithSummary(ReadSummary).Produces<UserProfileDetails>().ProducesProblem(StatusCodes.Status404NotFound);
        Profile(group.MapPut(DetailsPath, (Func<HttpContext, string, Task>)UserProfileEndpoint.UpdateAsync))
            .WithName(Update).WithSummary(UpdateSummary).Accepts<UserProfileInput>(JsonType).Produces<UserProfileDetails>()
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        Profile(group.MapGet(Roles, (HttpContext http, string id) => MembershipEndpoint.HandleAsync(http, id, remove: false)))
            .WithName(ReadRoles).Produces<UserRoleMemberships>().ProducesProblem(StatusCodes.Status404NotFound);
        Profile(group.MapPost(Roles, (HttpContext http, string id) => MembershipEndpoint.HandleAsync(http, id, remove: false)))
            .WithName(AssignRole).Accepts<RoleAssignment>(JsonType).Produces<UserRoleMemberships>()
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        Profile(group.MapPost(Roles + UserRoleMemberships.RemovalSuffix, (HttpContext http, string id) => MembershipEndpoint.HandleAsync(http, id, remove: true)))
            .WithName(RemoveRole).Accepts<RoleAssignment>(JsonType).Produces<UserRoleMemberships>()
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        MapClaims(group);
        MapDisablement(group);
        MapUnlock(group);
        MapRecovery(group);
        group.MapAccountDeletion();
        return endpoints;
    }

    /// <summary>Declares the finite problems shared by all three account editor operations.</summary>
    private static RouteHandlerBuilder Profile(RouteHandlerBuilder endpoint) => endpoint.ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    /// <summary>Publishes finite catalogue choices, current assignments and the version required to assign one allowed pair.</summary>
    private static void MapClaims(RouteGroupBuilder group)
    {
        var read = group.MapGet(ClaimsPath, (Func<HttpContext, string, Task>)ClaimEndpoint.HandleAsync).WithName(ReadClaims);
        var change = group.MapPost(ClaimsPath, (Func<HttpContext, string, Task>)ClaimEndpoint.HandleAsync).WithName(AssignClaim)
            .Accepts<AssignUserClaim>(JsonType).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<UserClaimAssignments>(read, change);
    }

    /// <summary>Publishes the independent status observation and reasoned conditional disable operation.</summary>
    private static void MapDisablement(RouteGroupBuilder group)
    {
        var read = group.MapGet(DisablePath, (Func<HttpContext, string, Task>)DisablementEndpoint.HandleAsync).WithName(ReadDisable);
        var change = group.MapPost(DisablePath, (Func<HttpContext, string, Task>)DisablementEndpoint.HandleAsync).WithName(Disable)
            .Accepts<DisableUser>(JsonType).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountStatus>(read, change);
    }

    /// <summary>Publishes the independent status observation and confirmed unlock operation.</summary>
    private static void MapUnlock(RouteGroupBuilder group)
    {
        var read = group.MapGet(UnlockPath, (Func<HttpContext, string, Task>)UnlockEndpoint.HandleAsync).WithName(ReadUnlock);
        var change = group.MapPost(UnlockPath, (Func<HttpContext, string, Task>)UnlockEndpoint.HandleAsync).WithName(Unlock)
            .Accepts<UnlockUser>(JsonType).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountLockout>(read, change);
    }

    /// <summary>Publishes the independent status observation and recovery request.</summary>
    private static void MapRecovery(RouteGroupBuilder group)
    {
        var read = group.MapGet(RecoveryPath, (Func<HttpContext, string, Task>)RecoveryEndpoint.HandleAsync).WithName(ReadRecovery);
        var change = group.MapPost(RecoveryPath, (Func<HttpContext, string, Task>)RecoveryEndpoint.HandleAsync).WithName(Recover)
            .Accepts<RequestUserRecovery>(JsonType).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountStatus>(read, change);
    }

    /// <summary>Describes the finite outcomes shared by reviewed ordinary account actions.</summary>
    private static void DescribeStatus<T>(RouteHandlerBuilder read, RouteHandlerBuilder change)
    {
        foreach (var route in new[] { read, change })
        {
            route.Produces<T>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
