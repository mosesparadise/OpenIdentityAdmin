using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises the native machine grant and the sample orders API with the credential and identity from a specific registration.</summary>
internal static class MachineClientProtocol
{
    private const string Scope = "orders.read";
    private const string Audience = "orders-api";
    private const string Error = "error";
    private const string Endpoint = "/connect/token";
    private const string ScopeField = "scope";
    private const string GrantField = "grant_type";
    private const string Grant = "client_credentials";
    private const string Machine = "machine";
    private const string Access = "access_token";
    private const string Basic = "Basic";
    private const string Separator = ":";
    private const string AccessType = "at+jwt";
    private const string AdminAudience = "identity-admin-api";
    private const string IdentityToken = "id_token";
    private const string RefreshToken = "refresh_token";
    private const string IdentityType = "identity_type";
    private const string SubjectPrefix = "machine:";
    private const string Subject = "sub";
    private const string Email = "email";

    /// <summary>Authenticates the service through HTTPS Basic on an exact client-credentials request.</summary>
    internal static async Task<HttpResponseMessage> TokenAsync(HttpClient issuer, string clientId, string scope, string secret, CancellationToken? cancellation = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue(Basic, Convert.ToBase64String(Encoding.UTF8.GetBytes(Uri.EscapeDataString(clientId) + Separator + Uri.EscapeDataString(secret))));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { [GrantField] = Grant, [ScopeField] = scope });
        return await issuer.SendAsync(request, cancellation ?? TestContext.Current.CancellationToken);
    }

    /// <summary>Uses the registered machine client ID and a single assigned resource scope over the actual token endpoint.</summary>
    internal static async Task<HttpResponseMessage> SignedTokenAsync(HttpClient issuer, string clientId, string signed)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [OpenIddictConstants.Parameters.GrantType] = OpenIddictConstants.GrantTypes.ClientCredentials,
            [OpenIddictConstants.Parameters.ClientId] = clientId,
            [OpenIddictConstants.Parameters.Scope] = ManagedConsentTest.ApiScope,
            [OpenIddictConstants.Parameters.ClientAssertionType] = OpenIddictConstants.ClientAssertionTypes.JwtBearer,
            [OpenIddictConstants.Parameters.ClientAssertion] = signed
        });
        return await issuer.PostAsync(Endpoint, form, TestContext.Current.CancellationToken);
    }

    /// <summary>Verifies the signature with the issuer's discovered public keys, expected audience, lifetime and nonhuman subject.</summary>
    internal static async Task VerifyAsync(HttpClient transport, string token, string id, string audience = Audience, string scope = Scope)
    {
        var issuer = transport.BaseAddress!;
        var signing = await ManagedIdentityTokenOracle.ReadKeysAsync(transport, issuer);
        var parameters = ManagedTokenValidation.Parameters(issuer, signing, AccessType);
        parameters.ValidateIssuerSigningKey = true;
        parameters.ValidAudience = audience;
        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var result = await handler.ValidateTokenAsync(token, parameters);
        Assert.True(result.IsValid);
        Assert.Equal(Machine, result.ClaimsIdentity.FindFirst(IdentityType)?.Value);
        Assert.Equal(SubjectPrefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(id))), result.ClaimsIdentity.FindFirst(Subject)?.Value);
        Assert.Equal(scope, result.ClaimsIdentity.FindFirst(ScopeField)?.Value);
        Assert.Equal(audience, Assert.Single(((JsonWebToken)result.SecurityToken).Audiences));
        Assert.Null(result.ClaimsIdentity.FindFirst(Email));
        if (audience == Audience)
        {
            await OrdersResourceTest.RequireAsync(token, parameters.ValidIssuer!, signing.GetSigningKeys());
        }
        parameters.ValidAudience = AdminAudience;
        Assert.False((await handler.ValidateTokenAsync(token, parameters)).IsValid);
    }

    /// <summary>Requires an application-only token response and uses its access token at the assigned sample API.</summary>
    internal static async Task RequireAccessAsync(HttpClient issuer, HttpResponseMessage response, string id)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var tokens = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.False(tokens.RootElement.TryGetProperty(IdentityToken, out _));
        Assert.False(tokens.RootElement.TryGetProperty(RefreshToken, out _));
        await VerifyAsync(issuer, tokens.RootElement.GetProperty(Access).GetString()!, id);
    }

    /// <summary>Requires a formatted OAuth error so infrastructure or routing failures cannot pass as a policy denial.</summary>
    internal static async Task RequireErrorAsync(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.False(body.RootElement.TryGetProperty(Access, out _));
        Assert.Equal(error, body.RootElement.GetProperty(Error).GetString());
    }
}
