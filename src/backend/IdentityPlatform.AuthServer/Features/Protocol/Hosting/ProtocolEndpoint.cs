using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OpenIddict.Server;
using OpenIddict.Server.AspNetCore;

namespace IdentityPlatform.AuthServer.Features.Protocol.Hosting;

/// <summary>Uses the pinned native URI resolution and endpoint inference for middleware routing, including native URI aliases.</summary>
internal static class ProtocolEndpoint
{
    private const string NoStore = "no-store";

    /// <summary>Reject wrong public metadata methods and unframed logout locally before native error serialization.</summary>
    internal static bool RejectTransport(HttpContext http, OpenIddictServerEndpointType endpoint)
    {
        var request = http.Request;
        if (endpoint is OpenIddictServerEndpointType.Configuration or OpenIddictServerEndpointType.JsonWebKeySet &&
            !HttpMethods.IsGet(request.Method))
        {
            http.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            http.Response.Headers.Allow = HttpMethods.Get;
        }
        else if (endpoint == OpenIddictServerEndpointType.EndSession &&
            !(HttpMethods.IsGet(request.Method) && request.QueryString.HasValue ||
                HttpMethods.IsPost(request.Method) && Administrator.IssuerLogoutInput.HasFormType(request)))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
        }
        else
        {
            return false;
        }
        http.Response.Headers.CacheControl = NoStore;
        http.Response.ContentLength = 0;
        return true;
    }

    /// <summary>Performs no extraction, validation or manager resolution; the actual native request independently repeats inference.</summary>
    internal static async ValueTask<OpenIddictServerEndpointType> ResolveAsync(HttpContext http)
    {
        var transaction = new OpenIddictServerTransaction
        {
            Options = http.RequestServices.GetRequiredService<IOptionsMonitor<OpenIddictServerOptions>>().CurrentValue,
            Logger = NullLogger.Instance,
            CancellationToken = http.RequestAborted
        };
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(http.Request);
        var context = new OpenIddictServerEvents.ProcessRequestContext(transaction);
        await new OpenIddictServerAspNetCoreHandlers.ResolveRequestUri().HandleAsync(context);
        await new OpenIddictServerHandlers.InferEndpointType().HandleAsync(context);
        return context.EndpointType;
    }
}
