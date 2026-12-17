using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercise the native revocation wire contract through real HTTPS without recording token or credential values.</summary>
internal static class RevocationEvidence
{
    private const string Path = "/connect/revoke", Discovery = "/.well-known/openid-configuration";
    private const string Endpoint = "revocation_endpoint", Methods = "revocation_endpoint_auth_methods_supported";
    private const string Algorithms = "revocation_endpoint_auth_signing_alg_values_supported", Algorithm = "RS256";
    private const string Basic = "Basic", Token = "token", Client = "client_id", Hint = "token_type_hint", Refresh = "refresh_token";
    private const string Signed = "client_assertion", Type = "client_assertion_type", Jwt = "urn:ietf:params:oauth:client-assertion-type:jwt-bearer";
    private const string SecretMethod = "client_secret_basic", PublicMethod = "none", SignedMethod = "private_key_jwt";
    private const string Cookie = "Set-Cookie", AccessAudit = "managed-access-client-revoked";
    internal const string FamilyAudit = "managed-offline-client-revoked";
    private const string Actor = "application", Accepted = "accepted";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>Submit an intentionally untrusted hint and exactly one client method.</summary>
    internal static async Task<HttpResponseMessage> SendAsync(HttpClient http, string client, string value, string? secret = null,
        string? assertion = null, bool duplicate = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path);
        List<KeyValuePair<string, string>> fields = [new(Token, value), new(Hint, Refresh)];
        if (secret is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(Basic, Convert.ToBase64String(Encoding.UTF8.GetBytes(
                Uri.EscapeDataString(client) + ':' + Uri.EscapeDataString(secret))));
        }
        else
        {
            fields.Add(new(Client, client));
        }
        if (assertion is not null)
        {
            fields.Add(new(Type, Jwt));
            fields.Add(new(Signed, assertion));
        }
        if (duplicate)
        {
            fields.Add(new(Token, value));
        }
        request.Content = new FormUrlEncodedContent(fields);
        return await http.SendAsync(request, Cancellation);
    }

    /// <summary>Require the same minimal native result after a real mutation and a no-op.</summary>
    internal static async Task EmptyAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.Location);
        Assert.False(response.Headers.Contains(Cookie));
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Cancellation));
        Assert.Empty(body.RootElement.EnumerateObject());
    }

    /// <summary>Require that exactly one committed event identifies the client itself.</summary>
    internal static async Task AuditAsync(ManagedCacheTestContext test, bool family = false)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var name = family ? FamilyAudit : AccessAudit;
        var audit = Assert.Single(await db.Set<SecurityAuditIntent>().Where(row => row.Event == name).ToArrayAsync(Cancellation));
        Assert.True(audit.ActorType == Actor && audit.ActorId == test.Id && audit.TargetId == test.Id && audit.Outcome == Accepted);
    }

    /// <summary>Exercise discovery, malformed requests, incorrect credentials, spent codes, access and duplicate revocation.</summary>
    internal static async Task WebAsync(ManagedCacheTestContext test, string access, string code, IntrospectionEvidence probe)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = test.Http.IssuerClient.BaseAddress
        };
        using var discovery = JsonDocument.Parse(await client.GetByteArrayAsync(Discovery, Cancellation));
        Assert.Equal(new Uri(client.BaseAddress!, Path).AbsoluteUri, discovery.RootElement.GetProperty(Endpoint).GetString());
        Assert.Equal(Algorithm, Assert.Single(discovery.RootElement.GetProperty(Algorithms).EnumerateArray()).GetString());
        Assert.Equal(new[] { SecretMethod, PublicMethod, SignedMethod },
            discovery.RootElement.GetProperty(Methods).EnumerateArray().Select(item => item.GetString()).Order(StringComparer.Ordinal).ToArray());
        using var wrong = await SendAsync(client, test.ClientIdentifier, access, NativeCacheProfile.Random());
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var malformed = await SendAsync(client, test.ClientIdentifier, access, test.Secret, duplicate: true);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        using var unknown = await SendAsync(client, test.ClientIdentifier, NativeCacheProfile.Random(), test.Secret);
        await EmptyAsync(unknown);
        using var spent = await SendAsync(client, test.ClientIdentifier, code, test.Secret);
        await EmptyAsync(spent);
        await probe.ActiveAsync(access);
        using var revoke = await SendAsync(client, test.ClientIdentifier, access, test.Secret);
        await EmptyAsync(revoke);
        using var repeat = await SendAsync(client, test.ClientIdentifier, access, test.Secret);
        await EmptyAsync(repeat);
        await probe.InactiveAsync(access);
        using var denied = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(denied);
        await AuditAsync(test);
    }
}
