using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using Microsoft.AspNetCore;
using Microsoft.Net.Http.Headers;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Introspection;

/// <summary>Require one canonical backchannel form and leave all credential extraction and validation to OpenIddict.</summary>
internal static class IntrospectionTransport
{
    internal const string Path = "/connect/introspect";
    private const string Basic = "Basic ", Form = "application/x-www-form-urlencoded";
    private const int HeaderLimit = 4096, HintLimit = 128;

    /// <summary>Reject browser transport, aliases, repeated fields and unsupported credentials before extraction.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        var request = context.Transaction.GetHttpRequest()!;
        if (!DeviceEndpoint.MatchesTarget(request.HttpContext, Path) || !HttpMethods.IsPost(request.Method) ||
            request.ContentLength is not (> 0 and <= AccountPolicy.BodyBytes) || request.Headers.ContentEncoding.Count != 0 ||
            request.Headers.Origin.Count != 0 || !MediaTypeHeaderValue.TryParse(request.ContentType, out var media) ||
            !media.MediaType.Equals(Form, StringComparison.OrdinalIgnoreCase))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        if (request.Headers.Authorization is not { Count: 1 } headers || headers[0] is not { Length: <= HeaderLimit } value ||
            !value.StartsWith(Basic, StringComparison.OrdinalIgnoreCase))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidClient);
            return;
        }
        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(context.CancellationToken);
        }
        catch (InvalidDataException)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        if (form.Files.Count != 0 || !form.ContainsKey(OpenIddictConstants.Parameters.Token) ||
            form.Any(pair => pair.Key is not (OpenIddictConstants.Parameters.Token or OpenIddictConstants.Parameters.TokenTypeHint) ||
                pair.Value.Count != 1 || pair.Value[0] is not { Length: > 0 } field ||
                field.Length > (pair.Key == OpenIddictConstants.Parameters.Token ? AccountPolicy.FormValueLength : HintLimit)))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
        }
    }
}
