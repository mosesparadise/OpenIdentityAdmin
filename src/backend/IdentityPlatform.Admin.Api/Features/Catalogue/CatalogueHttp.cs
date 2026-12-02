using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Catalogue;

namespace IdentityPlatform.Admin.Api.Features.Catalogue;

/// <summary>Adapts the established management budget/authentication/publication mechanisms to finite catalogue errors and read framing.</summary>
internal static class CatalogueHttp
{
    private const string Invalid = "Invalid catalogue request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "Catalogue access is forbidden.";
    private const string Missing = "Catalogue entry or deletion job not found.";
    private const string Conflict = "The catalogue entry conflicts with current state or is referenced.";
    private const string Precondition = "Reload the catalogue entry before submitting a new change.";
    private const string Unavailable = "The catalogue result is unavailable. Check its status before submitting again.";

    /// <summary>Sanitizes domain failures before passing them through the shared original-budget HTTP boundary.</summary>
    internal static Task RunAsync(HttpContext http, Func<IdentityPlatform.Core.Features.Applications.ApplicationReadBudget, TimeProvider, Task> operation) =>
        ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
        {
            try
            {
                await operation(budget, clock);
            }
            catch (CatalogueRejected rejected) { throw new ApplicationHttpRejected(CatalogueMutationOperation.Status(rejected.Failure)); }
        }, Title);

    /// <summary>Returns fixed recovery text without reflecting submitted names, native errors or approval material.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => Missing,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status412PreconditionFailed or StatusCodes.Status428PreconditionRequired => Precondition,
        _ => Unavailable
    };

    /// <summary>Maps only route-owned finite resource values to the shared public path vocabulary.</summary>
    internal static string Kind(CatalogueResource resource) => resource switch
    {
        CatalogueResource.Scope => CatalogueVersion.Scope,
        CatalogueResource.Audience => CatalogueVersion.Audience,
        _ => throw new InvalidOperationException()
    };
}
