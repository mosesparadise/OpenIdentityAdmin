using IdentityPlatform.Admin.Api.Features.ApiContracts;
using IdentityPlatform.Core.Features.ConfigurationHealth;

namespace IdentityPlatform.Admin.Api.Features.ConfigurationHealth;

/// <summary>Attach health observations to the explicitly enabled management API.</summary>
internal static class Setup
{
    private const string List = "ListConfigurationHealth", Summary = "Inspect application checks and finding history";
    private const string Evaluate = "EvaluateConfiguration", EvaluateSummary = "Check all fixed rules for one application", Json = "application/json";

    /// <summary>Expose bounded v1 inspection and a conditional, single-application check.</summary>
    internal static IEndpointRouteBuilder MapConfigurationHealth(this IEndpointRouteBuilder endpoints)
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
