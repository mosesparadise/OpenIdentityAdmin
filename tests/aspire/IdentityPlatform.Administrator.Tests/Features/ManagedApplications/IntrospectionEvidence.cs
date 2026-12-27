using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Core.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Features.Introspection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Drive real resource registration and an isolated Basic backchannel without emitting sensitive request or response data.</summary>
internal sealed class IntrospectionEvidence(ManagedCacheTestContext test, string id)
{
    private const string Path = "/connect/introspect", Resource = "orders-api", Api = "orders.read", Basic = "Basic";
    private const string Audiences = "/api/v1/audiences/", Display = "Orders API", Owner = "Orders team", Referenced = "referenced";
    private const string Active = "active", Subject = "sub", Client = "client_id", Audience = "aud", Expiry = "exp", Scope = "scope";
    private const string Token = "token", Hint = "token_type_hint", Access = "access_token", Error = "error", Invalid = "invalid_client";
    private const string Cookie = "Set-Cookie", Operator = "test-deployment", Discovery = "/.well-known/openid-configuration";
    private const string Endpoint = "introspection_endpoint", Methods = "introspection_endpoint_auth_methods_supported", Method = "client_secret_basic";
    private const int SecretBytes = 32, NextRevision = 2;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
    private string credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes));

    /// <summary>Resolve the protected API-created resource by ID, then run the actual one-shot writer under its own storage scope.</summary>
    internal static async Task<IntrospectionEvidence> CreateAsync(ManagedCacheTestContext test)
    {
        await using var scope = test.Http.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = await database.Set<ApiAudience>().Where(row => row.Resource == Resource).Select(row => row.Id).SingleAsync(Cancellation);
        var evidence = new IntrospectionEvidence(test, id);
        await evidence.WriteAsync(0, evidence.credential);
        return evidence;
    }

    /// <summary>Round-trip bounded stdin and exercise the production initializer with a fresh operation identifier.</summary>
    private async Task WriteAsync(long revision, string secret, bool disable = false)
    {
        using var input = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new
        {
            resource = Resource,
            audienceId = id,
            expectedRevision = revision,
            secret,
            operatorReference = Operator,
            operationId = Guid.NewGuid(),
            expiresAt = disable ? 0 : test.Http.Now.AddHours(1).ToUnixTimeSeconds()
        }));
        var request = await RegistrationInput.ReadAsync(input, Cancellation);
        await RegistrationWriter.RunAsync(test.Http.Environment.Issuer.Services, request, Cancellation);
    }

    /// <summary>Require minimal inactive results for every token outside this resource's current managed authority.</summary>
    internal async Task InactiveAsync(string value, HttpClient? transport = null)
    {
        using var response = await SendAsync(value, credential, transport: transport);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
        var field = Assert.Single(body.RootElement.EnumerateObject());
        Assert.True(field.Name == Active && field.Value.ValueKind == JsonValueKind.False);
    }

    /// <summary>Verify the complete active field set and independent application, audience and API scope values.</summary>
    internal async Task ActiveAsync(string value, string? subject = null, HttpClient? transport = null, string? expectedClient = null)
    {
        using var response = await SendAsync(value, credential, transport: transport);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
        var json = body.RootElement;
        Assert.Equal(new[] { Active, Audience, Client, Expiry, Scope, Subject }, json.EnumerateObject().Select(pair => pair.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.True(json.GetProperty(Active).GetBoolean() && json.GetProperty(Audience).GetString() == Resource);
        Assert.True(json.GetProperty(Client).GetString() == (expectedClient ?? test.ClientIdentifier) && json.GetProperty(Scope).GetString() == Api);
        Assert.True(json.GetProperty(Subject).GetString() is { Length: > 0 } actual && (subject is null || subject == actual));
        Assert.True(json.GetProperty(Expiry).GetInt64() > test.Http.Now.ToUnixTimeSeconds());
    }

    /// <summary>Measure exact discovery, explicit permission, wrong secret, invalid token, rotation and stale revision semantics.</summary>
    internal async Task VerifyAsync(string access, string subject)
    {
        using var http = Backchannel();
        using var discovery = JsonDocument.Parse(await http.GetByteArrayAsync(Discovery, Cancellation));
        Assert.Equal(new Uri(http.BaseAddress!, Path).AbsoluteUri, discovery.RootElement.GetProperty(Endpoint).GetString());
        Assert.Equal(Method, Assert.Single(discovery.RootElement.GetProperty(Methods).EnumerateArray()).GetString());
        await ActiveAsync(access, subject);
        await InactiveAsync(NativeCacheProfile.Random());
        await MalformedAsync(access);
        await DeniedAsync(access, null);
        await DeniedAsync(access, NativeCacheProfile.Random());
        await DeniedAsync(access, test.Secret, test.ClientIdentifier);
        await DeniedAsync(NativeCacheProfile.Random(), test.Secret, test.ClientIdentifier);
        var previous = credential;
        credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes));
        await SetAudienceAsync(false);
        await DeniedAsync(access, previous);
        await WriteAsync(1, credential);
        await DeniedAsync(access, credential);
        await SetAudienceAsync(true);
        await Assert.ThrowsAsync<InvalidDataException>(() => WriteAsync(1, previous));
        await DeniedAsync(access, previous);
        await ActiveAsync(access, subject);
    }

    /// <summary>A resource with only an introspection registration must still be retained before its first scope is assigned.</summary>
    internal async Task RequireReferenceAsync()
    {
        using var result = await test.Http.CatalogueAsync(HttpMethod.Get, Audiences + id);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var body = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.True(body.RootElement.GetProperty(Referenced).GetBoolean());
    }

    /// <summary>Pause or resume the genuine audience through its authenticated, versioned management operation.</summary>
    private async Task SetAudienceAsync(bool enabled)
    {
        using var current = await test.Http.CatalogueAsync(HttpMethod.Get, Audiences + id);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        var body = JsonSerializer.Serialize(new AudienceInput(Resource, Display, Owner, enabled), JsonSerializerOptions.Web);
        using var change = await test.Http.CatalogueAsync(HttpMethod.Put, Audiences + id, body, current.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);
    }

    /// <summary>An explicit disable blocks even a malformed-token probe with the replacement credential.</summary>
    internal async Task DisableAsync()
    {
        var replacement = Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretBytes));
        await WriteAsync(NextRevision, replacement, disable: true);
        await DeniedAsync(NativeCacheProfile.Random(), replacement);
    }

    /// <summary>Repeated token parameters, alternate credentials and oversized values never produce a token decision.</summary>
    private async Task MalformedAsync(string access)
    {
        const string InvalidRequest = "invalid_request";
        const int Oversized = 8193;
        KeyValuePair<string, string> token = new(Token, access);
        foreach (var form in new KeyValuePair<string, string>[][]
        {
            [token, token], [token, new(Client, Resource)], [new(Token, new string('x', Oversized))]
        })
        {
            using var response = await SendAsync(access, credential, fields: form);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
            var field = Assert.Single(body.RootElement.EnumerateObject());
            Assert.True(field.Name == Error && field.Value.GetString() == InvalidRequest);
        }
    }

    /// <summary>Neither an active nor inactive disclosure is permitted when authentication fails.</summary>
    private async Task DeniedAsync(string access, string? secret, string caller = Resource)
    {
        using var response = await SendAsync(access, secret, caller);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(Basic, Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
        var field = Assert.Single(body.RootElement.EnumerateObject());
        Assert.True(field.Name == Error && field.Value.GetString() == Invalid);
    }

    /// <summary>Use an independent resource server connection without issuer cookies or redirect following.</summary>
    private HttpClient Backchannel() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = test.Http.IssuerClient.BaseAddress
    };

    /// <summary>Send one canonical form through actual issuer HTTPS and require no cache, cookie or redirect.</summary>
    private async Task<HttpResponseMessage> SendAsync(string value, string? secret, string caller = Resource, IEnumerable<KeyValuePair<string, string>>? fields = null, HttpClient? transport = null)
    {
        using var owned = transport is null ? Backchannel() : null;
        var http = transport ?? owned!;
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        if (secret is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Basic, Convert.ToBase64String(Encoding.UTF8.GetBytes(
                Uri.EscapeDataString(caller) + ':' + Uri.EscapeDataString(secret))));
        }
        request.Content = new FormUrlEncodedContent(fields ?? new Dictionary<string, string> { [Token] = value, [Hint] = Access });
        var response = await http.SendAsync(request, Cancellation);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains(Cookie));
        return response;
    }
}
