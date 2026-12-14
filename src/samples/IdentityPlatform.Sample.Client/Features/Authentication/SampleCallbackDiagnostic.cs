using Microsoft.AspNetCore.Authentication;
using OpenIddict.Abstractions;
using OpenIddict.Client.AspNetCore;

namespace IdentityPlatform.Sample.Client.Features.Authentication;

/// <summary>Reports only a finite category from a native callback rejection to the development sample's private log.</summary>
internal static class SampleCallbackDiagnostic
{
    private const string LoggerCategory = "IdentityPlatform.Sample.Client.Callback";
    private const int RejectionEvent = 2401;
    private const string RejectionTemplate = "Sample callback reported {Rejection}.";
    private const string ErrorReference = "https://documentation.openiddict.com/errors/";
    private const string MissingCorrelation = ErrorReference + "ID2129";
    private const string MalformedCorrelation = ErrorReference + "ID2163";
    private const string ForgeryMismatch = ErrorReference + "ID2164";
    private const string RedeemedState = ErrorReference + "ID2139";
    private const string MissingIssuer = ErrorReference + "ID2029";
    private const string InvalidIssuer = ErrorReference + "ID2119";
    private const string UnexpectedIssuer = ErrorReference + "ID2120";
    private const string MissingClaim = ErrorReference + "ID2126";
    private const string InvalidAudience = ErrorReference + "ID2127";
    private const string MismatchedClaim = ErrorReference + "ID2128";
    private const string MissingSigningKey = ErrorReference + "ID2090";
    private const string InvalidSignature = ErrorReference + "ID2091";
    private const string MalformedClaim = ErrorReference + "ID2125";
    private const string InvalidStateContext = ErrorReference + "ID2130";
    private const string CommunicationFailure = ErrorReference + "ID2136";
    private const string InvalidJson = ErrorReference + "ID2137";
    private const string UnsupportedEncoding = ErrorReference + "ID2143";
    private const string UnsupportedResponse = ErrorReference + "ID2162";
    private const string CallbackMismatch = ErrorReference + "ID2138";
    private const string TokenRejected = ErrorReference + "ID2147";
    private const string RemoteHttpError = ErrorReference + "ID2161";
    private const string InvalidConfiguration = ErrorReference + "ID2170";
    private static readonly Action<ILogger, Rejection, Exception?> Write = LoggerMessage.Define<Rejection>(
        LogLevel.Warning, new EventId(RejectionEvent), RejectionTemplate);

    /// <summary>Observes the existing native result without changing the callback's status, credentials or failure handling.</summary>
    internal static void Observe(HttpContext context, AuthenticateResult result)
    {
        if (result.Succeeded || context.Response.StatusCode != StatusCodes.Status400BadRequest)
        {
            return;
        }
        try
        {
            var category = Classify(result.Properties?.GetString(OpenIddictClientAspNetCoreConstants.Properties.ErrorUri),
                result.Properties?.GetString(OpenIddictClientAspNetCoreConstants.Properties.Error));
            Write(context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerCategory), category, null);
        }
        catch (Exception) { /* Failure of a diagnostic sink must leave the original rejection intact. */ }
    }

    /// <summary>Compares opaque native reports to the pinned library's exact identifiers without interpreting or retaining other values.</summary>
    private static Rejection Classify(string? reference, string? error) => reference switch
    {
        MissingCorrelation => Rejection.CorrelationMissing,
        MalformedCorrelation => Rejection.CorrelationMalformed,
        ForgeryMismatch => Rejection.ForgeryBindingMismatch,
        RedeemedState => Rejection.StateAlreadyRedeemed,
        MissingIssuer or InvalidIssuer or UnexpectedIssuer => Rejection.IssuerParameter,
        MalformedClaim or MissingClaim or InvalidAudience or MismatchedClaim => Rejection.IdentityToken,
        _ when error == OpenIddictConstants.Errors.InvalidGrant => Rejection.InvalidGrant,
        MissingSigningKey or InvalidSignature => Rejection.TokenSignature,
        InvalidStateContext => Rejection.StateContext,
        CommunicationFailure => Rejection.RemoteTransport,
        InvalidJson or UnsupportedEncoding or UnsupportedResponse => Rejection.RemotePayload,
        CallbackMismatch => Rejection.CallbackMismatch,
        TokenRejected => Rejection.TokenRejected,
        RemoteHttpError => Rejection.RemoteHttpError,
        InvalidConfiguration => Rejection.Configuration,
        _ => Rejection.Other
    };

    private enum Rejection
    {
        Other, CorrelationMissing, CorrelationMalformed, ForgeryBindingMismatch, StateAlreadyRedeemed, IssuerParameter, IdentityToken, InvalidGrant,
        TokenSignature, StateContext, RemoteTransport, RemotePayload, CallbackMismatch, TokenRejected, RemoteHttpError, Configuration
    }
}
