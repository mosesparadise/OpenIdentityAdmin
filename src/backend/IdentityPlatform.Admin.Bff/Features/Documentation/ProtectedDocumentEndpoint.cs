using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Management.Documentation;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Admin.Bff.Features.Documentation;

/// <summary>Serves the two same-origin contracts to a current browser session from an explicitly composed host.</summary>
internal static class ProtectedDocumentEndpoint
{
    internal const string AdminPath = "/openapi/v1.json";
    internal const string BrowserPath = "/openapi/bff-v1.json";
    private const string ContentType = "application/json; charset=utf-8";
    private const string ContentPolicy = "default-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
    private const string ReferrerPolicy = "Referrer-Policy";
    private const string NoReferrer = "no-referrer";

    private const string InvalidRequest = "Invalid documentation request.";
    private const string SignIn = "Sign in to read the API documentation.";
    private const string Forbidden = "Documentation access is forbidden.";
    private const string Unavailable = "The API documentation is unavailable.";

    /// <summary>Maps only the two cookie-protected document reads when an authorized host composes them explicitly.</summary>
    internal static IEndpointRouteBuilder MapProtectedDocuments(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(AdminPath, (HttpContext http) => ReadAsync(http, browser: false)).ExcludeFromDescription();
        endpoints.MapGet(BrowserPath, (HttpContext http) => ReadAsync(http, browser: true)).ExcludeFromDescription().WithDocumentPerVersion();
        return endpoints;
    }

    /// <summary>Buffers filtered content and rechecks the original cookie generation, credential and source deadline before writing.</summary>
    internal static Task ReadAsync(HttpContext http, bool browser) => ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
    {
        http.Response.Headers.ContentSecurityPolicy = ContentPolicy;
        http.Response.Headers[ReferrerPolicy] = NoReferrer;
        var path = browser ? BrowserPath : AdminPath;
        var original = await OriginalAsync(http, path, clock, budget);
        var local = browser ? await DocumentationDocument.GenerateAsync(http.RequestServices, ApiContracts.Setup.DocumentName, budget.Token) : null;
        var upstream = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().DocumentAsync(original.Access, budget.Token);
        var bytes = upstream.Project(local);
        await RequireCurrentAsync(http, original, upstream, clock, budget);
        http.Response.ContentType = ContentType;
        http.Response.ContentLength = bytes.Length;
        await http.Response.Body.WriteAsync(bytes, budget.Token);
    }, Problem);

    /// <summary>Checks current upstream reader authority and browser generation before admitting each local renderer request.</summary>
    internal static async Task AdmitViewerAsync(HttpContext http, string path, RequestDelegate next)
    {
        var admitted = false;
        await ApplicationMutationBoundary.RunAsync(http, async (budget, clock) =>
        {
            var original = await OriginalAsync(http, path, clock, budget);
            var upstream = await http.RequestServices.GetRequiredService<ApplicationProxyTransport>().DocumentAsync(original.Access, budget.Token);
            await RequireCurrentAsync(http, original, upstream, clock, budget);
            admitted = true;
        }, Problem);
        if (admitted)
        {
            await next(http);
        }
    }

    /// <summary>Validates the exact browser request and loads its retained session and server-held credential within the original budget.</summary>
    private static async Task<ApplicationBrowserState> OriginalAsync(HttpContext http, string path, TimeProvider clock, ApplicationReadBudget budget)
    {
        if (!await ValidRequestAsync(http, path))
        {
            throw new ApplicationProxyRejected(StatusCodes.Status400BadRequest);
        }
        var original = await ApplicationBrowserState.ReadAsync(http, clock) ?? throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        budget.RequireCurrent();
        return original;
    }

    /// <summary>Requires unchanged local generation and both original authority deadlines after all downstream work.</summary>
    private static async Task RequireCurrentAsync(HttpContext http, ApplicationBrowserState original, DocumentationResult upstream, TimeProvider clock, ApplicationReadBudget budget)
    {
        var current = await ApplicationBrowserState.ReadAsync(http, clock);
        budget.RequireCurrent();
        var now = clock.GetUtcNow();
        if (current is null || !original.Same(current) || original.Expiry(now) is null || current.Expiry(now) is null || upstream.ExpiresAt <= now)
        {
            throw new ApplicationProxyRejected(StatusCodes.Status401Unauthorized);
        }
    }

    /// <summary>Accepts a bodyless GET on its exact path from the browser's configured origin without a caller-supplied bearer.</summary>
    private static async Task<bool> ValidRequestAsync(HttpContext http, string path) => !http.Request.PathBase.HasValue &&
        ApplicationBrowserRequest.Exact(http, path) && ApplicationBrowserRequest.Origin(http, required: false) && BrowserLoginRequest.Get(http.Request) &&
        !http.Request.Headers.ContainsKey(HeaderNames.ContentEncoding) && http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody != true &&
        await BrowserLoginRequest.EmptyAsync(http);

    /// <summary>Reports only the status of this documentation read without echoing upstream errors.</summary>
    private static string Problem(int status) => status switch
    {
        StatusCodes.Status400BadRequest => InvalidRequest,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        _ => Unavailable
    };
}
