using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Bff.Features.ConfigurationHealth;

/// <summary>Attach health observations to the authenticated browser surface.</summary>
internal static class Setup
{
    private const string List = "ListBrowserConfigurationHealth", Summary = "Inspect application checks and finding history";
    private const string Evaluate = "EvaluateBrowserConfiguration", EvaluateSummary = "Confirm an application configuration check", Json = "application/json";

    /// <summary>Expose the bounded v1 read with typed problem responses.</summary>
    internal static IEndpointRouteBuilder MapConfigurationHealthProxy(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapManagementGroup().MapGet(DashboardRules.Route, (Func<HttpContext, Task>)ConfigurationEndpoint.ReadAsync)
            .WithName(List).WithSummary(Summary).Produces<DashboardPage>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        endpoints.MapManagementGroup().MapPost(EvaluationRequest.Route, (HttpContext http, string id) => EvaluationEndpoint.EvaluateAsync(http, id))
            .WithName(Evaluate).WithSummary(EvaluateSummary).Accepts<EvaluationConfirmation>(Json).Produces<EvaluationReceipt>()
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }
}
