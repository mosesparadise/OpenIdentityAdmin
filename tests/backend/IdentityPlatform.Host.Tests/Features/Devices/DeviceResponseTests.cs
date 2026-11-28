using System.Text;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using Microsoft.AspNetCore.Http;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Admits only the actual native JSON response for the device endpoint and its status and headers.</summary>
public sealed class DeviceResponseTests
{
    private const string JsonMedia = "application/json";
    private const string OtherMedia = "text/html";
    private const string NoStore = "no-store";
    private const string Cacheable = "public";
    private const string Other = "different";
    private const string Description = "request pending";
    private const string Uri = "https://issuer.example.test/verify";
    private const string Code = "code";
    private const string Access = "access";
    private const string Identity = "identity";
    private const string HeaderCookie = "test=1";
    private const int Lifetime = 600;
    private const int Interval = 5;

    /// <summary>Requires matching logical status, a non-cacheable JSON response and exactly the documented OAuth error fields.</summary>
    [Theory]
    [InlineData(Errors.AuthorizationPending, StatusCodes.Status400BadRequest, true)]
    [InlineData(Errors.InvalidClient, StatusCodes.Status401Unauthorized, true)]
    [InlineData(Errors.ServerError, StatusCodes.Status500InternalServerError, true)]
    [InlineData(Errors.AccessDenied, StatusCodes.Status200OK, false)]
    public async Task Given_DeviceError_When_NativeErrorIsFormatted_Then_StatusAndErrorFieldsMatch(string error, int status, bool expected)
    {
        var transaction = new OpenIddictServerTransaction
        {
            EndpointType = OpenIddictServerEndpointType.Token,
            Response = new() { Error = error, ErrorDescription = Description, ErrorUri = Uri }
        };
        using var capture = Capture(status);
        var body = new Dictionary<string, object> { [Parameters.Error] = error, [Parameters.ErrorDescription] = Description, [Parameters.ErrorUri] = Uri };
        await WriteAsync(capture, JsonSerializer.Serialize(body));
        if (expected)
        {
            DeviceResponse.Require(capture, transaction);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => DeviceResponse.Require(capture, transaction));
        }
    }

    /// <summary>Device authorization returns a code pair and verification URI. Token redemption returns only the signed access and identity output.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Given_SuccessfulDeviceOperation_When_WireVocabularyIsChecked_Then_OnlyTheEndpointFieldsAreAdmitted(bool authorization, bool addWrongField)
    {
        var response = authorization
            ? new OpenIddictResponse { DeviceCode = Code, UserCode = Code, VerificationUri = Uri, ExpiresIn = Lifetime }
            : new OpenIddictResponse { AccessToken = Access, IdToken = Identity, TokenType = TokenTypes.Bearer, ExpiresIn = Lifetime, Scope = Scopes.OpenId };
        if (authorization)
        {
            response.SetParameter(Parameters.Interval, Interval);
        }
        if (addWrongField)
        {
            response.SetParameter(authorization ? Parameters.AccessToken : Parameters.DeviceCode, Other);
        }
        var transaction = new OpenIddictServerTransaction { Response = response, EndpointType = authorization ? OpenIddictServerEndpointType.DeviceAuthorization : OpenIddictServerEndpointType.Token };
        using var capture = Capture(StatusCodes.Status200OK);
        var fields = response.GetParameters().ToDictionary(pair => pair.Key, pair => (JsonElement)pair.Value);
        await WriteAsync(capture, JsonSerializer.Serialize(fields));
        if (addWrongField)
        {
            Assert.Throws<InvalidOperationException>(() => DeviceResponse.Require(capture, transaction));
        }
        else
        {
            DeviceResponse.Require(capture, transaction);
        }
    }

    /// <summary>Any change to the captured status, headers, response map or field values prevents publication.</summary>
    [Theory]
    [InlineData(ResponseChange.NoNativeResponse)]
    [InlineData(ResponseChange.EmptyResponse)]
    [InlineData(ResponseChange.MediaMissing)]
    [InlineData(ResponseChange.MediaChanged)]
    [InlineData(ResponseChange.Cache)]
    [InlineData(ResponseChange.Cookie)]
    [InlineData(ResponseChange.Location)]
    [InlineData(ResponseChange.FieldAdded)]
    [InlineData(ResponseChange.FieldDropped)]
    [InlineData(ResponseChange.FieldChanged)]
    public async Task Given_NativeDeviceResponse_When_TheSealedResponseDiffers_Then_PublicationIsRefused(ResponseChange change)
    {
        var transaction = new OpenIddictServerTransaction { EndpointType = OpenIddictServerEndpointType.Token, Response = new() { AccessToken = Access } };
        using var capture = Capture(StatusCodes.Status200OK);
        var body = new Dictionary<string, string> { [Parameters.AccessToken] = Access };
        ChangeResponse(transaction, capture, body, change);
        await WriteAsync(capture, JsonSerializer.Serialize(body));
        Assert.Throws<InvalidOperationException>(() => DeviceResponse.Require(capture, transaction));
    }

    /// <summary>Varies one observed header, native field or serialized body field at a time.</summary>
    private static void ChangeResponse(OpenIddictServerTransaction transaction, ProtocolResponseCapture capture, Dictionary<string, string> body, ResponseChange change)
    {
        switch (change)
        {
            case ResponseChange.NoNativeResponse:
                transaction.Response = null;
                break;
            case ResponseChange.EmptyResponse:
                transaction.Response = new();
                break;
            case ResponseChange.MediaMissing:
                capture.Headers.Remove(Microsoft.Net.Http.Headers.HeaderNames.ContentType);
                break;
            case ResponseChange.MediaChanged:
                capture.Headers.ContentType = OtherMedia;
                break;
            case ResponseChange.Cache:
                capture.Headers.CacheControl = Cacheable;
                break;
            case ResponseChange.Cookie:
                capture.Headers.SetCookie = HeaderCookie;
                break;
            case ResponseChange.Location:
                capture.Headers.Location = Uri;
                break;
            case ResponseChange.FieldAdded:
                body[Parameters.Scope] = Scopes.OpenId;
                break;
            case ResponseChange.FieldDropped:
                body.Clear();
                break;
            case ResponseChange.FieldChanged:
                body[Parameters.AccessToken] = Other;
                break;
        }
    }

    /// <summary>Creates a staged response owned by a real bounded storage request.</summary>
    private static ProtocolResponseCapture Capture(int status)
    {
        var capture = new ProtocolResponseCapture(new ProtocolStorageRequest(TimeProvider.System, TestContext.Current.CancellationToken)) { StatusCode = status };
        capture.Headers.ContentType = JsonMedia;
        capture.Headers.CacheControl = NoStore;
        return capture;
    }

    /// <summary>Writes through the real buffer and seals the response before the publication check.</summary>
    private static async Task WriteAsync(ProtocolResponseCapture capture, string body)
    {
        await capture.Body.WriteAsync(Encoding.UTF8.GetBytes(body), TestContext.Current.CancellationToken);
        await capture.SealAsync();
    }

    /// <summary>Names one independent mismatch between the native response and the emitted HTTP representation.</summary>
    public enum ResponseChange
    {
        NoNativeResponse, EmptyResponse, MediaMissing, MediaChanged, Cache, Cookie, Location, FieldAdded, FieldDropped, FieldChanged
    }
}
