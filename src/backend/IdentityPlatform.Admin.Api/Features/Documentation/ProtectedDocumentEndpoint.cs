using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Management.Documentation;
using Microsoft.AspNetCore.Http.Features;

namespace IdentityPlatform.Admin.Api.Features.Documentation;

/// <summary>Serves the downstream contract only through explicitly composed, genuine administrator bearer and current source authority.</summary>
internal static class ProtectedDocumentEndpoint
{
    internal const string Path = "/openapi/v1.json";
    private const string Json = "application/json";
    private const string Invalid = "Invalid documentation request.";
    private const string Unavailable = "The documentation is unavailable.";
    private const string SignIn = "Sign in required.";

    /// <summary>Maps one fixed GET for an opt-in host without activating the general OpenAPI route or either viewer.</summary>
    internal static IEndpointRouteBuilder MapProtectedApiDocument(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Path, FetchAsync).ExcludeFromDescription().WithDocumentPerVersion();
        return endpoints;
    }

    /// <summary>Authenticates once, then observes the native token, session and grants after the authoritative document is generated.</summary>
    private static Task FetchAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!ApplicationHttpBoundary.Exact(http, Path) || !HttpMethods.IsGet(http.Request.Method) || http.Request.ContentLength is not (null or 0) ||
            http.Request.Headers.TransferEncoding.Count != 0 || http.Request.Headers.ContentEncoding.Count != 0 ||
            http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true || await http.Request.Body.ReadAsync(new byte[1], budget.Token) != 0)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var source = await DocumentationDocument.GenerateAsync(http.RequestServices, ApiContracts.Setup.DocumentName, budget.Token);
        var reader = await ReadAsync(http.RequestServices, identity, source, clock, budget.Token);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(reader.Document);
        if (bytes.Length > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        budget.RequireCurrent();
        if (clock.GetUtcNow().ToUnixTimeSeconds() >= reader.ExpiresAt)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status401Unauthorized);
        }
        http.Response.OnStarting(() =>
        {
            if (http.Response.StatusCode == StatusCodes.Status200OK)
            {
                http.Response.Headers[DocumentationDocument.ExpiryHeader] = reader.ExpiresAt.ToString(CultureInfo.InvariantCulture);
            }
            return Task.CompletedTask;
        });
        http.Response.ContentType = Json;
        http.Response.ContentLength = bytes.Length;
        await http.Response.Body.WriteAsync(bytes, budget.Token);
    }, status => status == StatusCodes.Status401Unauthorized ? SignIn : status == StatusCodes.Status400BadRequest ? Invalid : Unavailable);

    /// <summary>Owns one rollback-only read transaction and releases its stores before returning buffered publication authority.</summary>
    private static async Task<ApiCurrentAccess.ReaderDocument> ReadAsync(IServiceProvider request, ApiIdentity identity,
        JsonObject source, TimeProvider clock, CancellationToken token)
    {
        await using var scope = request.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<PlatformDbContext>();
        await using var transaction = await CeremonyTransaction.OpenApiReadAsync(database, services.GetRequiredService<NativeOperation>(), identity.Subject, token);
        await services.GetRequiredService<ProtocolStorageSelection>().SelectApiReadAsync(transaction, database, identity.Subject);
        var callback = services.GetRequiredService<ApiResourceProfile>().Callback;
        return await ApiCurrentAccess.ProjectAsync(services, database, transaction, identity, callback, clock, source)
            ?? throw new ApplicationHttpRejected(StatusCodes.Status401Unauthorized);
    }
}
