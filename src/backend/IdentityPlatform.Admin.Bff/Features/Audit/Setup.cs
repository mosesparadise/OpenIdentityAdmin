using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Audit;

namespace IdentityPlatform.Admin.Bff.Features.Audit;

/// <summary>Publish the read-only audit journals on the enabled v1 management surface.</summary>
internal static class Setup
{
    private const string Operation = "ListBrowserAuditEvents";
    private const string Summary = "Search redacted platform or administrator session audit events";

    /// <summary>Expose only the bounded collection and finite failure responses.</summary>
    internal static IEndpointRouteBuilder MapAuditProxy(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(AuditRules.Route, (Func<HttpContext, Task>)AuditEndpoint.ReadAsync)
            .WithName(Operation).WithSummary(Summary).Produces<AuditPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
