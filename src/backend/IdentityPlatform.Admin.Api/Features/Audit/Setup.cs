using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Admin.Api.Features.Audit;

/// <summary>Publish the read-only platform journal on the enabled v1 management surface.</summary>
internal static class Setup
{
    private const string Access = "ReadSessionAuditAccess", AccessSummary = "Check live permission to read administrator session history";
    private const string Operation = "ListAuditEvents";
    private const string Summary = "Search redacted platform audit events";

    /// <summary>Expose only the bounded collection and finite failure responses.</summary>
    internal static IEndpointRouteBuilder MapAudit(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(AuditRules.Route, (Func<HttpContext, Task>)AuditEndpoint.ReadAsync)
            .WithName(Operation).WithSummary(Summary).Produces<AuditPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        endpoints.MapManagementGroup().MapGet(SessionAuditRules.Route, (Func<HttpContext, Task>)AuditEndpoint.AccessAsync)
            .WithName(Access).WithSummary(AccessSummary).Produces<SessionAuditAccess>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
