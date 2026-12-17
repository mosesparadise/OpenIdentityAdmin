using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using Microsoft.AspNetCore;
using Microsoft.Net.Http.Headers;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.AuthServer.Features.Protocol.Revocation;

/// <summary>Bound the raw transport before OpenIddict extracts credentials or parses the submitted token.</summary>
internal static class RevocationTransport
{
    internal const string Path = "/connect/revoke";
    private const string Basic = "Basic ", Form = "application/x-www-form-urlencoded";
    private const int HeaderLimit = 4096, HintLimit = 128;

    /// <summary>Accept one canonical HTTPS form with exactly one client identification method.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ProcessRequestContext context)
    {
        var request = context.Transaction.GetHttpRequest()!;
        if (!DeviceEndpoint.MatchesTarget(request.HttpContext, Path) || !HttpMethods.IsPost(request.Method) ||
            request.ContentLength is not (> 0 and <= AccountPolicy.BodyBytes) || request.Headers.ContentEncoding.Count != 0 ||
            !MediaTypeHeaderValue.TryParse(request.ContentType, out var media) || !media.MediaType.Equals(Form, StringComparison.OrdinalIgnoreCase))
        {
            context.Reject(Errors.InvalidRequest);
            return;
        }
        try
        {
            var form = await request.ReadFormAsync(context.CancellationToken);
            if (form.Files.Count != 0 || !form.ContainsKey(Parameters.Token) ||
                form.Any(pair => pair.Key is not (Parameters.Token or Parameters.TokenTypeHint or Parameters.ClientId or
                    Parameters.ClientAssertion or Parameters.ClientAssertionType) || pair.Value.Count != 1 ||
                    pair.Value[0] is not { Length: > 0 and <= AccountPolicy.FormValueLength }) ||
                form[Parameters.TokenTypeHint].ToString().Length > HintLimit)
            {
                context.Reject(Errors.InvalidRequest);
            }
            else if (!ValidClient(request, form))
            {
                context.Reject(Errors.InvalidClient);
            }
        }
        catch (InvalidDataException)
        {
            context.Reject(Errors.InvalidRequest);
        }
    }

    /// <summary>Public clients present an ID. Signed clients additionally present exactly one bounded assertion and type.</summary>
    private static bool ValidClient(HttpRequest request, IFormCollection form)
    {
        var assertion = form.ContainsKey(Parameters.ClientAssertion) || form.ContainsKey(Parameters.ClientAssertionType);
        if (request.Headers.Authorization.Count != 0)
        {
            return !assertion && !form.ContainsKey(Parameters.ClientId) && request.Headers.Origin.Count == 0 &&
                request.Headers.Authorization is { Count: 1 } headers && headers[0] is { Length: <= HeaderLimit } value &&
                value.StartsWith(Basic, StringComparison.OrdinalIgnoreCase);
        }
        return ManagedDemand.Candidate(form[Parameters.ClientId].ToString()) && (!assertion ||
            request.Headers.Origin.Count == 0 && form[Parameters.ClientAssertionType] == ClientAssertionTypes.JwtBearer &&
            form[Parameters.ClientAssertion].ToString() is { Length: > 0 and <= ClientAssertionShape.MaximumBytes } proof && proof.All(char.IsAscii));
    }
}
