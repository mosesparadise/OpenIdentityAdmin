using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Checks issuer routing before dispatch, including which endpoint may claim a token request and the public human entry response.</summary>
public sealed class DeviceRoutingTests
{
    private const string Https = "https";
    private const string Form = "application/x-www-form-urlencoded";
    private const string Text = "text/plain";
    private const string Verification = "/connect/verify";
    private const string Entry = "/account/device";
    private const string Token = "/connect/token";
    private const string Query = "?other=1";
    private const string NoStore = "no-store";

    /// <summary>A browser visiting the exact verification address receives a non-cacheable redirect to the issuer's code-entry page.</summary>
    [Theory]
    [InlineData("GET", "", StatusCodes.Status302Found)]
    [InlineData("POST", "", StatusCodes.Status400BadRequest)]
    [InlineData("GET", Query, StatusCodes.Status400BadRequest)]
    public async Task Given_HumanVerificationEndpoint_When_Opened_Then_OnlyAnExactGetRedirects(string method, string query, int expected)
    {
        await using var storage = new StorageRequestProbe();
        var request = new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken);
        await request.RunAsync(storage.Factory, async (scope, token) =>
        {
            using var capture = new ProtocolResponseCapture(request);
            var http = new DefaultHttpContext();
            http.Features.Set<IHttpResponseFeature>(capture);
            http.Request.Scheme = Https;
            http.Request.Method = method;
            http.Request.Path = Verification;
            http.Request.QueryString = new(query);
            http.Features.GetRequiredFeature<IHttpRequestFeature>().RawTarget = Verification + query;
            var publication = new DevicePublication();
            var result = await DeviceEndpoint.TryAsync(http, scope, OpenIddictServerEndpointType.EndUserVerification, publication, token);
            Assert.Equal(ProtocolResponseOutcome.ReadOnly, result);
            Assert.Equal(expected, capture.StatusCode);
            Assert.Equal(NoStore, capture.Headers.CacheControl.ToString());
            Assert.Equal(expected == StatusCodes.Status302Found ? Entry : string.Empty, capture.Headers.Location.ToString());
            publication.Require();
            await Assert.ThrowsAsync<InvalidOperationException>(() => publication.FreezeAsync(http));
            return true;
        });
    }

    /// <summary>Unrelated grants and endpoints keep their handlers, and the device publisher has no response to expose.</summary>
    [Theory]
    [InlineData(OpenIddictServerEndpointType.Authorization, "GET", null, null)]
    [InlineData(OpenIddictServerEndpointType.Token, "GET", null, null)]
    [InlineData(OpenIddictServerEndpointType.Token, "POST", Text, null)]
    [InlineData(OpenIddictServerEndpointType.Token, "POST", Form, GrantTypes.ClientCredentials)]
    [InlineData(OpenIddictServerEndpointType.Token, "POST", Form, null)]
    public async Task Given_SharedEndpoint_When_RequestDoesNotSelectDeviceGrant_Then_TheOriginalHandlerRetainsIt(OpenIddictServerEndpointType endpoint, string method, string? media, string? grant)
    {
        await using var storage = new StorageRequestProbe();
        var request = new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken);
        await request.RunAsync(storage.Factory, async (scope, token) =>
        {
            var http = new DefaultHttpContext();
            http.Request.Method = method;
            http.Request.Path = Token;
            http.Request.ContentType = media;
            if (media == Form)
            {
                var fields = new Dictionary<string, StringValues>();
                if (grant is not null)
                {
                    fields[Parameters.GrantType] = grant;
                }
                http.Request.Form = new FormCollection(fields);
            }
            var publication = new DevicePublication();
            Assert.Null(await DeviceEndpoint.TryAsync(http, scope, endpoint, publication, token));
            publication.Require();
            await Assert.ThrowsAsync<InvalidOperationException>(() => publication.FreezeAsync(http));
            return true;
        });
    }
}
