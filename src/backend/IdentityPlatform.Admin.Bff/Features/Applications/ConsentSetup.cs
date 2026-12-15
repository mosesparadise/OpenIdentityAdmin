using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Publishes the separate consent read, review and confirmation contracts.</summary>
internal static class ConsentSetup
{
    private const string Path = "/applications/{id}" + ConsentRules.Suffix;
    internal const string Get = "GetBrowserApplicationConsent", Preview = "ReviewBrowserApplicationConsent", Confirm = "ChangeBrowserApplicationConsent";
    private const string ReadSummary = "Read the current web sign-in policy with preapproval permission and recent MFA";
    private const string PreviewSummary = "Review a replacement sign-in policy and resolve every account without making changes";
    private const string WriteSummary = "Confirm a reviewed policy and revoke existing access. Exceptions block sign-in pending issuer support.";
    private const string JsonType = "application/json";

    /// <summary>Require both original versions on preview and confirmation.</summary>
    internal static void Map(IEndpointRouteBuilder app)
    {
        var read = app.MapManagementGroup().MapGet(Path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, null))
            .WithName(Get).WithSummary(ReadSummary).Produces<ConsentReview>();
        var review = app.MapManagementGroup().MapPost(Path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, ApplicationProxyAction.ReviewConsent))
            .WithName(Preview).WithSummary(PreviewSummary).Produces<ConsentReview>();
        var write = app.MapManagementGroup().MapPut(Path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, ApplicationProxyAction.ChangeConsent))
            .WithName(Confirm).WithSummary(WriteSummary).Produces<ConsentReview>();
        foreach (var change in new[] { review, write })
        {
            change.Accepts<ConsentChange>(JsonType).ProducesProblem(StatusCodes.Status412PreconditionFailed).ProducesProblem(StatusCodes.Status428PreconditionRequired);
        }
        foreach (var endpoint in new[] { read, review, write })
        {
            endpoint.ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
                .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound)
                .ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        }
    }
}
