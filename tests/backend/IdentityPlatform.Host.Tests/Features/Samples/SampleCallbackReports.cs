using IdentityPlatform.Sample.Client.Features.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using OpenIddict.Client.AspNetCore;

namespace IdentityPlatform.Host.Tests.Features.Samples;

/// <summary>Verifies the closed diagnostic vocabulary against native error and reference fields independent of authentication.</summary>
internal static class SampleCallbackReports
{
    private const string Reference = "https://documentation.openiddict.com/errors/";
    private const string Unknown = "synthetic-unlisted-value";
    private const string InvalidGrant = "invalid_grant";

    private static readonly (string Reference, string Code, string Category)[] Reports =
    [
        (Reference + "ID2129", Unknown, "CorrelationMissing"),
        (Reference + "ID2163", Unknown, "CorrelationMalformed"),
        (Reference + "ID2164", Unknown, "ForgeryBindingMismatch"),
        (Reference + "ID2139", Unknown, "StateAlreadyRedeemed"),
        (Reference + "ID2119", Unknown, "IssuerParameter"),
        (Reference + "ID2128", Unknown, "IdentityToken"),
        (Reference + "ID2090", Unknown, "TokenSignature"),
        (Reference + "ID2091", Unknown, "TokenSignature"),
        (Reference + "ID2125", Unknown, "IdentityToken"),
        (Reference + "ID2130", Unknown, "StateContext"),
        (Reference + "ID2136", Unknown, "RemoteTransport"),
        (Reference + "ID2137", Unknown, "RemotePayload"),
        (Reference + "ID2143", Unknown, "RemotePayload"),
        (Reference + "ID2162", Unknown, "RemotePayload"),
        (Reference + "ID2138", Unknown, "CallbackMismatch"),
        (Reference + "ID2147", Unknown, "TokenRejected"),
        (Reference + "ID2161", Unknown, "RemoteHttpError"),
        (Reference + "ID2170", Unknown, "Configuration"),
        (Reference + "ID2147", InvalidGrant, "InvalidGrant"),
        (Unknown, InvalidGrant, "InvalidGrant"),
        (Unknown + Reference + "ID2129", Unknown, "Other"),
        (Reference + "ID2129" + Unknown, Unknown, "Other"),
        (Unknown, InvalidGrant.ToUpperInvariant(), "Other")
    ];

    /// <summary>Checks exact matches and rejects altered prefixes, suffixes and code casing without changing the original HTTP status.</summary>
    internal static void Require(IServiceProvider services, SampleCallbackLog log)
    {
        foreach (var report in Reports)
        {
            var properties = new AuthenticationProperties();
            properties.SetString(OpenIddictClientAspNetCoreConstants.Properties.ErrorUri, report.Reference);
            properties.SetString(OpenIddictClientAspNetCoreConstants.Properties.Error, report.Code);
            properties.SetString(OpenIddictClientAspNetCoreConstants.Properties.ErrorDescription, Unknown);
            var context = new DefaultHttpContext { RequestServices = services };
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            SampleCallbackDiagnostic.Observe(context, AuthenticateResult.Fail(Unknown, properties));
            log.Require(report.Category);
            Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
            Assert.Empty(context.Response.Headers);
        }
    }
}
