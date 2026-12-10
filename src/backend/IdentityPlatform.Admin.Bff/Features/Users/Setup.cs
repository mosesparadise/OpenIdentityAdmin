using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Users;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Composes the authorized, cookie-only user directory at the supported management version.</summary>
internal static class Setup
{
    private const string DisableProof = "GetBrowserDisableUserAntiforgery";
    private const string RecoveryPath = Detail + RequestUserRecovery.Suffix, Recover = "RequestBrowserUserRecovery", ReadRecovery = "GetBrowserUserRecovery";
    private const string RecoveryProof = "GetBrowserUserRecoveryAntiforgery";
    private const string UnlockPath = Detail + UnlockUser.Suffix, Unlock = "UnlockBrowserUser", ReadUnlock = "GetBrowserUserLockout";
    private const string UnlockProof = "GetBrowserUnlockUserAntiforgery";
    private const string DisablePath = Detail + DisableUser.Suffix, Disable = "DisableBrowserUser", ReadDisable = "GetBrowserUserDisablement";
    private const string RemoveRole = "RemoveBrowserUserRole";
    private const string Claims = Detail + UserClaimAssignments.Suffix, ReadClaims = "GetBrowserUserClaims", AssignClaim = "AssignBrowserUserClaim";
    private const string ClaimProof = "GetBrowserUserClaimAntiforgery";
    private const string ListUsers = "ListBrowserUsers";
    private const string Detail = UserDirectoryRules.Collection + "/{id}";
    private const string GetAntiforgery = "GetBrowserUserAntiforgery";
    private const string GetProfile = "GetBrowserUserProfile";
    private const string CreateProfile = "CreateBrowserUser";
    private const string UpdateProfile = "UpdateBrowserUserProfile";
    private const string Memberships = Detail + UserRoleMemberships.Suffix, ReadMemberships = "GetBrowserUserRoles", AssignRole = "AssignBrowserUserRole";
    private const string Summary = "Search users through the current browser session";

    /// <summary>Maps the directory, user editor and local native proof to their shared supported API version.</summary>
    internal static IEndpointRouteBuilder MapUsersProxy(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapManagementGroup();
        group.MapGet(UserDirectoryRules.Collection, (Func<HttpContext, Task>)UserDirectoryProxy.HandleAsync)
            .WithName(ListUsers).WithSummary(Summary).Produces<UserPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapGet(UserDirectoryRules.Collection + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserProfileProxy.TokenAsync)
            .WithName(GetAntiforgery).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var get = group.MapGet(Detail, (HttpContext http, string id) => UserProfileProxy.HandleAsync(http, HttpMethod.Get, id))
            .WithName(GetProfile).Produces<UserProfileDetails>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        var create = group.MapPost(UserDirectoryRules.Collection, (Func<HttpContext, Task>)(http => UserProfileProxy.HandleAsync(http, HttpMethod.Post)))
            .WithName(CreateProfile).Accepts<UserProfileInput>(UserProfileRequest.Json).Produces<UserProfileDetails>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict);
        var update = group.MapPut(Detail, (HttpContext http, string id) => UserProfileProxy.HandleAsync(http, HttpMethod.Put, id))
            .WithName(UpdateProfile).Accepts<UserProfileInput>(UserProfileRequest.Json).Produces<UserProfileDetails>()
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        var memberships = group.MapGet(Memberships, (HttpContext http, string id) => MembershipProxy.HandleAsync(http, id, remove: false)).WithName(ReadMemberships)
            .Produces<UserRoleMemberships>().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        var assign = group.MapPost(Memberships, (HttpContext http, string id) => MembershipProxy.HandleAsync(http, id, remove: false)).WithName(AssignRole)
            .Accepts<RoleAssignment>(UserProfileRequest.Json).Produces<UserRoleMemberships>().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        var remove = group.MapPost(Memberships + UserRoleMemberships.RemovalSuffix, (HttpContext http, string id) => MembershipProxy.HandleAsync(http, id, remove: true))
            .WithName(RemoveRole).Accepts<RoleAssignment>(UserProfileRequest.Json).Produces<UserRoleMemberships>().ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        foreach (var endpoint in new[] { get, create, update, memberships, assign, remove })
        {
            endpoint.ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
        MapDisablement(group);
        MapUnlock(group);
        MapRecovery(group);
        MapClaims(group);
        UserDeletionSetup.Map(group);
        return endpoints;
    }

    /// <summary>Publishes the independent status observation and reasoned conditional disable operation.</summary>
    private static void MapDisablement(RouteGroupBuilder group)
    {
        group.MapGet(UserDirectoryRules.Collection + DisableUser.Suffix + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserProfileProxy.DisableProofAsync)
            .WithName(DisableProof).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var read = group.MapGet(DisablePath, (Func<HttpContext, string, Task>)AccountActionProxy.DisableAsync).WithName(ReadDisable);
        var change = group.MapPost(DisablePath, (Func<HttpContext, string, Task>)AccountActionProxy.DisableAsync).WithName(Disable)
            .Accepts<DisableUser>(UserProfileRequest.Json).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountStatus>(read, change);
    }

    /// <summary>Publishes the independent status observation and confirmed unlock operation.</summary>
    private static void MapUnlock(RouteGroupBuilder group)
    {
        group.MapGet(UserDirectoryRules.Collection + UnlockUser.Suffix + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserProfileProxy.UnlockProofAsync)
            .WithName(UnlockProof).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var read = group.MapGet(UnlockPath, (Func<HttpContext, string, Task>)AccountActionProxy.UnlockAsync).WithName(ReadUnlock);
        var change = group.MapPost(UnlockPath, (Func<HttpContext, string, Task>)AccountActionProxy.UnlockAsync).WithName(Unlock)
            .Accepts<UnlockUser>(UserProfileRequest.Json).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountLockout>(read, change);
    }

    /// <summary>Publishes the independent status observation and recovery request.</summary>
    private static void MapRecovery(RouteGroupBuilder group)
    {
        group.MapGet(UserDirectoryRules.Collection + RequestUserRecovery.Suffix + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserProfileProxy.RecoveryProofAsync)
            .WithName(RecoveryProof).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var read = group.MapGet(RecoveryPath, (Func<HttpContext, string, Task>)AccountActionProxy.RecoveryAsync).WithName(ReadRecovery);
        var change = group.MapPost(RecoveryPath, (Func<HttpContext, string, Task>)AccountActionProxy.RecoveryAsync).WithName(Recover)
            .Accepts<RequestUserRecovery>(UserProfileRequest.Json).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<AccountStatus>(read, change);
    }

    /// <summary>Publishes the managed claim review, conditional assignment and independent browser proof.</summary>
    private static void MapClaims(RouteGroupBuilder group)
    {
        group.MapGet(UserDirectoryRules.Collection + UserClaimAssignments.Suffix + UserProfileRequest.Antiforgery, (Func<HttpContext, Task>)UserClaimsProxy.TokenAsync)
            .WithName(ClaimProof).Produces<UserAntiforgeryToken>().ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        var read = group.MapGet(Claims, (Func<HttpContext, string, Task>)UserClaimsProxy.HandleAsync).WithName(ReadClaims);
        var change = group.MapPost(Claims, (Func<HttpContext, string, Task>)UserClaimsProxy.HandleAsync).WithName(AssignClaim)
            .Accepts<AssignUserClaim>(UserProfileRequest.Json).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        DescribeStatus<UserClaimAssignments>(read, change);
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
