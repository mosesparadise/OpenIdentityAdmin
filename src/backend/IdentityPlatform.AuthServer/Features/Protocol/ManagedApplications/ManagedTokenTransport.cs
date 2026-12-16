using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Bounds the sole managed backchannel profile before native Basic authentication and code validation.</summary>
internal static class ManagedTokenTransport
{
    private const int MaximumHeaderLength = 4096;
    private const int MaximumFieldLength = 4096;
    private const int MachineFieldCount = 2;
    private const int FieldCount = 4;
    private const string Basic = "Basic ";
    private const string FormType = "application/x-www-form-urlencoded";

    /// <summary>Selects only a token endpoint carrying Basic framing; the library still authenticates the decoded client and secret.</summary>
    internal static bool Candidate(OpenIddictServerEvents.ProcessRequestContext context) =>
        context.EndpointType == OpenIddictServerEndpointType.Token && context.Transaction.GetHttpRequest() is { } request &&
        request.Headers.Authorization.Count == 1 && request.Headers.Authorization[0] is { } value && value.StartsWith(Basic, StringComparison.Ordinal);

    /// <summary>Rejects aliases, duplicates, body client credentials, extensions and ambiguous raw framing before normalization.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        var request = context.Transaction.GetHttpRequest()!;
        if (!request.IsHttps || !HttpMethods.IsPost(request.Method) || request.Path != ProtocolOptions.TokenPath ||
            request.PathBase.HasValue || request.QueryString.HasValue ||
            request.HttpContext.Features.Get<IHttpRequestFeature>()?.RawTarget != ProtocolOptions.TokenPath ||
            request.Headers.Authorization[0] is not { Length: > 0 and <= MaximumHeaderLength } ||
            request.Headers.ContentEncoding.Count != 0 || !request.HasFormContentType ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var media) || !media.MediaType.Equals(FormType, StringComparison.OrdinalIgnoreCase))
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        var fields = await request.ReadFormAsync(context.CancellationToken);
        if (fields[OpenIddictConstants.Parameters.GrantType] == OpenIddictConstants.GrantTypes.RefreshToken)
        {
            if (!context.Options.GrantTypes.Contains(OpenIddictConstants.GrantTypes.RefreshToken) || request.Headers.Origin.Count != 0 ||
                !Renewal(fields, assertion: false))
            {
                context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            }
            return;
        }
        if (fields[OpenIddictConstants.Parameters.GrantType] == OpenIddictConstants.GrantTypes.ClientCredentials)
        {
            if (fields.Count != MachineFieldCount || fields.Keys.Any(name => name is not (OpenIddictConstants.Parameters.GrantType or OpenIddictConstants.Parameters.Scope)) ||
                fields[OpenIddictConstants.Parameters.GrantType].Count != 1 || fields.Files.Count != 0 || request.Headers.Origin.Count != 0 ||
                fields[OpenIddictConstants.Parameters.Scope].Count != 1 || MachineClientRules.ReadScopes(fields[OpenIddictConstants.Parameters.Scope]) is null)
            {
                context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            }
            return;
        }
        if (fields.Count != FieldCount || fields.Files.Count != 0 || fields.Any(pair => !Allowed(pair.Key) ||
            pair.Value.Count != 1 || pair.Value[0] is not { Length: > 0 and <= MaximumFieldLength }) ||
            fields[OpenIddictConstants.Parameters.GrantType] != OpenIddictConstants.GrantTypes.AuthorizationCode)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
        }
    }

    /// <summary>Allow a single native credential and an optional bounded subset. No audience or resource input is accepted.</summary>
    internal static bool Renewal(IFormCollection form, bool assertion) => form.Files.Count == 0 &&
        form.ContainsKey(OpenIddictConstants.Parameters.RefreshToken) && form.ContainsKey(OpenIddictConstants.Parameters.GrantType) &&
        form.All(field => field.Value.Count == 1 && field.Value[0] is { Length: > 0 } &&
            (field.Key is OpenIddictConstants.Parameters.GrantType or OpenIddictConstants.Parameters.RefreshToken or OpenIddictConstants.Parameters.Scope
                ? field.Value[0]!.Length <= MaximumFieldLength
                : assertion && field.Key is OpenIddictConstants.Parameters.ClientId or OpenIddictConstants.Parameters.ClientAssertion or OpenIddictConstants.Parameters.ClientAssertionType));

    /// <summary>Enumerates the exact native code exchange fields, excluding all alternate authentication or grant modes.</summary>
    private static bool Allowed(string field) => field is OpenIddictConstants.Parameters.GrantType or OpenIddictConstants.Parameters.Code or
        OpenIddictConstants.Parameters.RedirectUri or OpenIddictConstants.Parameters.CodeVerifier;
}
