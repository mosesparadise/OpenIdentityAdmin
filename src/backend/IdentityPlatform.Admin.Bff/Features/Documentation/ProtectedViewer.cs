using System.Collections.Frozen;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Admin.Bff.Features.Documentation;

/// <summary>Composes the protected viewers and contracts as one optional branch ahead of the ordinary BFF router.</summary>
internal static class ProtectedViewer
{
    private const string Swagger = "/" + DocumentationPolicy.SwaggerRoute;
    private const string Scalar = DocumentationPolicy.ScalarRoute;
    private const string Slash = "/";
    private const string NoStore = "no-store";
    private const string NoSniff = "nosniff";
    private static readonly FrozenSet<string> ViewerPaths = new[]
    {
        Scalar, Scalar + Slash, Scalar + "/v1", Scalar + "/bff-v1",
        Scalar + "/scalar.js", Scalar + "/scalar.aspnetcore.js", Scalar + "/favicon.svg",
        Swagger, Swagger + Slash, Swagger + "/index.html", Swagger + "/swagger-ui.css", Swagger + "/swagger-ui-bundle.js",
        DocumentationPolicy.ScalarAsset, DocumentationPolicy.SwaggerAsset, DocumentationPolicy.ThemeAsset
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>Owns all dispatch under the two documentation prefixes, including vendor middleware and unknown selectors.</summary>
    internal static IApplicationBuilder UseProtectedDocumentation(this IApplicationBuilder app) => app.MapWhen(context =>
        context.Request.Path.StartsWithSegments(DocumentationPolicy.DocumentationRoot) || context.Request.Path.StartsWithSegments(DocumentationPolicy.OpenApiRoot),
        branch =>
        {
            var settings = branch.ApplicationServices.GetRequiredService<IOptions<DocumentationOptions>>().Value;
            branch.Use(ProtectAsync);
            branch.UseRouting();
            Setup.MapSwagger(branch, settings);
            branch.UseEndpoints(endpoints =>
            {
                endpoints.MapProtectedDocuments();
                Setup.MapScalar(endpoints, settings);
                Setup.MapAssets(endpoints);
            });
        });

    /// <summary>Authorizes only fixed viewer targets before vendor dispatch; the two documents perform their own publication checks.</summary>
    private static Task ProtectAsync(HttpContext http, RequestDelegate next)
    {
        var path = http.Request.Path.Value;
        if (path is ProtectedDocumentEndpoint.AdminPath or ProtectedDocumentEndpoint.BrowserPath)
        {
            return next(http);
        }
        if (path is not null && ViewerPaths.Contains(path))
        {
            return DocumentationPolicy.InvokeAsync(http, context => ProtectedDocumentEndpoint.AdmitViewerAsync(context, path, next));
        }
        http.Response.Headers.CacheControl = NoStore;
        http.Response.Headers.XContentTypeOptions = NoSniff;
        http.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }
}
