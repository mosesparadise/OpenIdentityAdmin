using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Fixtures;
using Microsoft.IdentityModel.JsonWebTokens;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises native device authorization and validates the resulting tokens independently of the registration and approval transport.</summary>
internal static class PublicDeviceProtocol
{
    internal const string VerificationPath = "/connect/verify";
    internal const string DevicePath = "/connect/device";
    private const string TokenPath = "/connect/token";
    private const string UserInfoPath = "/connect/userinfo";
    private const string IdentityType = "JWT";
    private const string AccessType = "at+jwt";
    private const string Bearer = "Bearer";
    internal const int Lifetime = 600;

    /// <summary>Uses the actual backchannel endpoint, native nonempty opaque references and the issuer's separate verification URI.</summary>
    internal static async Task<(string Device, string User)> IssueAsync(HttpClient device, string scopes, string clientId)
    {
        using var response = await device.PostAsync(DevicePath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [OpenIddictConstants.Parameters.ClientId] = clientId,
            [OpenIddictConstants.Parameters.Scope] = scopes
        }), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(new Uri(device.BaseAddress!, VerificationPath).AbsoluteUri, body.GetProperty(OpenIddictConstants.Parameters.VerificationUri).GetString());
        Assert.InRange(body.GetProperty(OpenIddictConstants.Parameters.ExpiresIn).GetInt32(), 1, Lifetime);
        return (body.GetProperty(OpenIddictConstants.Parameters.DeviceCode).GetString()!, body.GetProperty(OpenIddictConstants.Parameters.UserCode).GetString()!);
    }

    /// <summary>Checks the standard OAuth result at the real HTTPS endpoint without retaining the authorization material in assertion output.</summary>
    internal static async Task<JsonElement?> PollAsync(HttpClient device, string code, string? error, string clientId)
    {
        using var response = await device.PostAsync(TokenPath, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [OpenIddictConstants.Parameters.ClientId] = clientId,
            [OpenIddictConstants.Parameters.GrantType] = OpenIddictConstants.GrantTypes.DeviceCode,
            [OpenIddictConstants.Parameters.DeviceCode] = code
        }), TestContext.Current.CancellationToken);
        Assert.Equal(error is null ? HttpStatusCode.OK : HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        Assert.Equal(error is null, body.TryGetProperty(OpenIddictConstants.Parameters.AccessToken, out var access));
        if (error is not null)
        {
            Assert.Equal(error, body.GetProperty(OpenIddictConstants.Parameters.Error).GetString());
            return null;
        }
        Assert.False(string.IsNullOrEmpty(access.GetString()));
        Assert.False(string.IsNullOrEmpty(body.GetProperty(OpenIddictConstants.Parameters.IdToken).GetString()));
        return body;
    }

    /// <summary>Validates both signatures against discovery keys, their distinct audiences and consented identity-claim destinations.</summary>
    internal static async Task RequireTokensAsync(FactorClock clock, HttpClient device, JsonElement body, string clientId, string subject, bool disclosure)
    {
        var keys = await ManagedIdentityTokenOracle.ReadKeysAsync(device, device.BaseAddress!);
        foreach (var identity in new[] { true, false })
        {
            var parameters = ManagedTokenValidation.Parameters(device.BaseAddress!, keys, identity ? IdentityType : AccessType);
            parameters.ValidateAudience = identity || disclosure;
            parameters.ValidAudience = identity ? clientId : ManagedConsentTest.Resource;
            parameters.LifetimeValidator = (from, to, _, _) => (from is null || from <= clock.Now.UtcDateTime) && to > clock.Now.UtcDateTime;
            var field = identity ? OpenIddictConstants.Parameters.IdToken : OpenIddictConstants.Parameters.AccessToken;
            var result = await new JsonWebTokenHandler { MapInboundClaims = false }.ValidateTokenAsync(body.GetProperty(field).GetString(), parameters);
            Assert.True(result.IsValid, result.Exception?.GetType().Name);
            var token = Assert.IsType<JsonWebToken>(result.SecurityToken);
            Assert.True(token.Subject == subject);
            Assert.True(token.Audiences.ToHashSet(StringComparer.Ordinal).SetEquals(identity ? [clientId] : disclosure ? [ManagedConsentTest.Resource] : []));
            Assert.Equal(identity && disclosure, token.TryGetPayloadValue<string>(OpenIddictConstants.Claims.Email, out var address));
            Assert.Equal(identity && disclosure, token.TryGetPayloadValue<bool>(OpenIddictConstants.Claims.EmailVerified, out var verified));
            if (!identity && disclosure)
            {
                await OrdersResourceTest.RequireAsync(token.EncodedToken, device.BaseAddress!.AbsoluteUri,
                    keys.GetSigningKeys(), clock);
            }
            if (identity && disclosure)
            {
                Assert.True(address == ManagedConsentTest.Address && verified);
            }
        }
        await RequireUserInfoAsync(device, body.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!, subject, disclosure);
    }

    /// <summary>Validates the redeemed token at the real issuer against the enrolled subject and the identity-only scope.</summary>
    private static async Task RequireUserInfoAsync(HttpClient device, string access, string subject, bool disclosure)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, UserInfoPath);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, access);
        using var response = await device.SendAsync(request, TestContext.Current.CancellationToken);
        await ManagedConsentTest.RequireAsync(response, subject, disclosure ? ManagedConsentTest.Address : null, verified: true);
    }
}
