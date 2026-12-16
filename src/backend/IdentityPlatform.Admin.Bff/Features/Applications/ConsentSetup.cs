using IdentityPlatform.Admin.Bff.Features.ApiContracts;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Admin.Bff.Features.Applications;

/// <summary>Publishes the separate consent read, review and confirmation contracts.</summary>
internal static class ConsentSetup
{
    private const string Path = "/applications/{id}" + ConsentRules.Suffix;
    internal const string Get = "GetBrowserApplicationConsent", Preview = "ReviewBrowserApplicationConsent", Confirm = "ChangeBrowserApplicationConsent";
    private const string AccessPath = "/applications/{id}" + ConsentRules.AccessSuffix;
    internal const string ReadAccess = "GetBrowserApplicationAccessPolicy", ReviewAccess = "ReviewBrowserApplicationAccessPolicy", ChangeAccess = "ChangeBrowserApplicationAccessPolicy";
    private const string ReadSummary = "Read the current web sign-in policy with preapproval permission and recent MFA";
    private const string PreviewSummary = "Review a replacement sign-in policy and resolve every account without making changes";
    private const string WriteSummary = "Confirm a reviewed policy and revoke existing access. Exceptions cover openid sign-in only.";
    private const string AccessReadSummary = "Read the current web policy with preapproval and offline permissions and recent MFA";
    private const string AccessPreviewSummary = "Review explicit, first-party, external or offline mode. Offline requires explicit user consent.";
    private const string AccessWriteSummary = "Confirm a reviewed policy and revoke existing access. Choose explicit to withdraw offline access or sign-in exceptions.";
    private const string JsonType = "application/json";

    /// <summary>Require both original versions on preview and confirmation.</summary>
    internal static void Map(IEndpointRouteBuilder app)
    {
        MapPolicy(app, false);
        MapPolicy(app, true);
    }

    /// <summary>Retain the sign-in operation and publish a separate surface requiring both permissions.</summary>
    private static void MapPolicy(IEndpointRouteBuilder app, bool accessPolicy)
    {
        var path = accessPolicy ? AccessPath : Path;
        var read = app.MapManagementGroup().MapGet(path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, null, accessPolicy))
            .WithName(accessPolicy ? ReadAccess : Get).WithSummary(accessPolicy ? AccessReadSummary : ReadSummary).Produces<ConsentReview>();
        var review = app.MapManagementGroup().MapPost(path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, ApplicationProxyAction.ReviewConsent, accessPolicy))
            .WithName(accessPolicy ? ReviewAccess : Preview).WithSummary(accessPolicy ? AccessPreviewSummary : PreviewSummary).Produces<ConsentReview>();
        var write = app.MapManagementGroup().MapPut(path, (HttpContext http, string id) => ConsentProxy.HandleAsync(http, id, ApplicationProxyAction.ChangeConsent, accessPolicy))
            .WithName(accessPolicy ? ChangeAccess : Confirm).WithSummary(accessPolicy ? AccessWriteSummary : WriteSummary).Produces<ConsentReview>();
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
