using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Separate Basic backchannel framing from the fixed administrator assertion and browser query transports.</summary>
internal static class ManagedPushTransport
{
    private const int Maximum = 4096;
    private const string Basic = "Basic ", Form = "application/x-www-form-urlencoded";

    /// <summary>Only the library may decode or authenticate the header.</summary>
    internal static bool Candidate(OpenIddictServerEvents.BaseContext context) =>
        context.EndpointType == OpenIddictServerEndpointType.PushedAuthorization &&
        context.Transaction.GetHttpRequest()?.Headers.Authorization is { Count: 1 } header &&
        header[0] is { Length: > 0 and <= Maximum } value && value.StartsWith(Basic, StringComparison.Ordinal);

    /// <summary>Reject aliases, duplicates, request references and alternate credentials before native normalization.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        var request = context.Transaction.GetHttpRequest()!;
        if (!request.IsHttps || !HttpMethods.IsPost(request.Method) || request.Path != ProtocolOptions.ParPath ||
            request.QueryString.HasValue || request.HttpContext.Features.Get<IHttpRequestFeature>()?.RawTarget != ProtocolOptions.ParPath ||
            request.Headers.Origin.Count != 0 || request.Headers.ContentEncoding.Count != 0 || !request.HasFormContentType ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var media) || !media.MediaType.Equals(Form, StringComparison.OrdinalIgnoreCase))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        var fields = await request.ReadFormAsync(context.CancellationToken);
        if (fields.Files.Count != 0 || fields.Any(field => !ManagedTransport.Allowed(field.Key) ||
            field.Key is OpenIddictConstants.Parameters.RequestUri or OpenIddictConstants.Parameters.ClientId ||
            field.Value.Count != 1 || field.Value[0] is not { Length: > 0 and <= Maximum }))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
        }
    }
}
