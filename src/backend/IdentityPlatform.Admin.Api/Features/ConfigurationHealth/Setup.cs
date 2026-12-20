using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Api.Features.ConfigurationHealth;

/// <summary>Attach health observations to the explicitly enabled management API.</summary>
internal static class Setup
{
    private const string List = "ListConfigurationHealth", Summary = "Inspect application checks and finding history";

    /// <summary>Expose the bounded v1 read with typed problem responses.</summary>
    internal static IEndpointRouteBuilder MapConfigurationHealth(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(DashboardRules.Route, (Func<HttpContext, Task>)ConfigurationEndpoint.ReadAsync)
            .WithName(List).WithSummary(Summary).Produces<DashboardPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
