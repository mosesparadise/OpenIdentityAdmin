using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.Http.Features;

namespace IdentityPlatform.Admin.Api.Features.Applications;

/// <summary>Admits only the exact protected consent subresource and a distinct noncommitting review before each decision.</summary>
internal static class ConsentEndpoint
{
    private const string Separator = "/", Current = ".", Parent = "..", Transfer = "Transfer-Encoding", Encoding = "Content-Encoding";

    /// <summary>Use the original native bearer and API deadline through cleanup and publication.</summary>
    internal static Task HandleAsync(HttpContext http, string id, string method, bool accessPolicy) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var request = await ParseAsync(http, id, method, accessPolicy);
        var actor = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var result = await ConsentOperation.ExecuteAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), actor, request,
            http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
        await ApplicationHttpBoundary.PublishAsync(http, result.Output, StatusCodes.Status200OK, result.Version, budget,
            () => actor.ExpiresAt > clock.GetUtcNow() && result.Output.ExpiresAt > clock.GetUtcNow());
    });

    /// <summary>Validate canonical paths, exact wire methods, bounded strict JSON and both preconditions before admission.</summary>
    private static async Task<ConsentRequest> ParseAsync(HttpContext http, string id, string method, bool accessPolicy)
    {
        if (!ApplicationEditorRules.IsText(id, ApplicationProjection.IdentifierLength) || id is Current or Parent || http.Request.Method != method)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var path = ApplicationListEndpoint.Path + Separator + Uri.EscapeDataString(id) + (accessPolicy ? ConsentRules.AccessSuffix : ConsentRules.Suffix);
        if (method == HttpMethods.Get)
        {
            if (!ApplicationHttpBoundary.Exact(http, path) || http.Request.ContentLength is not (null or 0) ||
                http.Request.Headers.ContainsKey(Transfer) || http.Request.Headers.ContainsKey(Encoding) ||
                http.Features.Get<IHttpRequestBodyDetectionFeature>()?.CanHaveBody == true || await http.Request.Body.ReadAsync(new byte[1], http.RequestAborted) != 0)
            {
                throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
            }
            return new(id, null, null, accessPolicy);
        }
        try
        {
            var (bytes, version) = await ApplicationMutationInput.ReadAsync(http, path, method, true, malformedStatus: StatusCodes.Status400BadRequest);
            var change = ApplicationJson.Parse<ConsentChange>(bytes);
            return (accessPolicy || change.Mode != ConsentRules.Offline) && ConsentRules.Valid(change, method == HttpMethods.Put)
                ? new(id, version, change, accessPolicy) : throw new InvalidDataException();
        }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or JsonException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }
}
