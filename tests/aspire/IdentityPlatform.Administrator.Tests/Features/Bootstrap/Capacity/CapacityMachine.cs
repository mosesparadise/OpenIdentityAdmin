using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Testing.Capacity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Verify machine-only exchanges using public discovery material and independent committed-state observations.</summary>
internal sealed class CapacityMachine
{
    private const string RateDenied = "Too many sign-in requests. Wait a minute and try again.";
    private const string Client = "capacity-indexer", Display = "Synthetic order indexer", Wrong = "invalid-credential";
    private const string Invalid = "invalid_client", AccessType = "at+jwt", Cookie = "Set-Cookie", Json = "application/json";
    private const string Issued = "machine-token-issued", Application = "application", Accepted = "accepted";
    private const string Revision = "managed_revision_2", Scope = "managed_scope_", Audience = "managed_audience_";
    private const int Lifetime = 300, ResponseFields = 3, MaxBytes = 32_768;
    private readonly HashSet<Guid> audits = [];
    private readonly ManagedCacheTestContext context;
    internal ManagedCacheTestContext Context => context;
    private readonly string scopeId;
    private readonly HttpClient[] issuers;
    private readonly TokenValidationParameters validation;
    private readonly ConcurrentDictionary<string, (DateTime Created, DateTime Expires)> observed = new(StringComparer.Ordinal);

    /// <summary>Retain only test-local client material and validated entry metadata. Never export these through the report.</summary>
    private CapacityMachine(ManagedCacheTestContext context, string scopeId, HttpClient primary, HttpClient peer, TokenValidationParameters validation)
    {
        this.context = context;
        this.scopeId = scopeId;
        issuers = [primary, peer];
        this.validation = validation;
    }

    /// <summary>Do not send cookies or follow redirects on a machine channel.</summary>
    internal static HttpClient Transport(Uri address) => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        BaseAddress = address,
        MaxResponseContentBufferSize = MaxBytes
    };

    /// <summary>Use genuine protected registration and scope assignment. Fetch trusted keys before starting the measurement.</summary>
    internal static async Task<CapacityMachine> CreateAsync(ApplicationHttpFixture http, HttpClient primary, HttpClient peer, CancellationToken token)
    {
        var machine = await RegisterAsync(http, Client, token);
        var scopeId = await ManagedConsentTest.SeedAsync(machine, machine: true);
        using var rejected = await MachineClientProtocol.TokenAsync(peer, Client, ManagedConsentTest.ApiScope, Wrong, token);
        await MachineClientProtocol.RequireErrorAsync(rejected, HttpStatusCode.Unauthorized, Invalid);
        var issuer = http.Environment.Profile.Issuer;
        var keys = await ManagedIdentityTokenOracle.ReadKeysAsync(primary, issuer);
        var parameters = ManagedTokenValidation.Parameters(issuer, keys, AccessType);
        parameters.ValidateIssuerSigningKey = true;
        parameters.ValidAudience = ManagedConsentTest.Resource;
        return new(machine, scopeId, primary, peer, parameters);
    }

    /// <summary>Use the protected machine creation path for a new independent client without reseeding the catalogue.</summary>
    internal static async Task<ManagedCacheTestContext> RegisterAsync(ApplicationHttpFixture http, string client, CancellationToken token)
    {
        var expiry = http.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var input = JsonSerializer.Serialize(new ApplicationMachineCreate(client, Display, expiry), JsonSerializerOptions.Web);
        using var created = await http.CreateAsync(input, machine: true);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var service = await created.Content.ReadFromJsonAsync<ApplicationCredentialOutput>(cancellationToken: token);
        Assert.NotNull(service);
        Assert.Equal(MachineClientRules.Profile, service.Application.Profile);
        return new ManagedCacheTestContext(http, service.Application.Id, client, string.Empty, service.ClientSecret);
    }

    /// <summary>Submit one Basic-authenticated client credentials request. Reject redirects, cookies and extra token fields.</summary>
    internal async Task<CapacityOutcome> ExchangeAsync(CapacityOffer offer, CancellationToken token)
    {
        using var response = await MachineClientProtocol.TokenAsync(issuers[offer.Node], Client, ManagedConsentTest.ApiScope, context.Secret, token);
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
        {
            return response.Headers.CacheControl?.NoStore == true && !response.Headers.Contains(Cookie) && response.Headers.Location == null &&
                await response.Content.ReadAsStringAsync(token) == RateDenied ? CapacityOutcome.Throttled : CapacityOutcome.SecurityFailure;
        }
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return CapacityOutcome.Denied;
        }
        if (response.Headers.CacheControl?.NoStore != true || response.Headers.Contains(Cookie) ||
            response.Content.Headers.ContentType?.MediaType != Json)
        {
            return CapacityOutcome.SecurityFailure;
        }
        try
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            var root = body.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != ResponseFields ||
                !root.TryGetProperty(Parameters.TokenType, out var type) || type.GetString() != TokenTypes.Bearer ||
                !root.TryGetProperty(Parameters.ExpiresIn, out var lifetime) || !lifetime.TryGetInt32(out var seconds) ||
                seconds is <= 0 or > Lifetime || !root.TryGetProperty(Parameters.AccessToken, out var access) ||
                access.GetString() is not { Length: > 0 } value)
            {
                return CapacityOutcome.Malformed;
            }
            return await ValidateAsync(value) ? CapacityOutcome.Success : CapacityOutcome.SecurityFailure;
        }
        catch (JsonException)
        {
            return CapacityOutcome.Malformed;
        }
    }

    /// <summary>Require a unique native token ID, exact nonhuman subject and one authorized scope and audience.</summary>
    private async Task<bool> ValidateAsync(string access)
    {
        var handler = new JsonWebTokenHandler { MapInboundClaims = false };
        var result = await handler.ValidateTokenAsync(access, validation);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt ||
            !jwt.Audiences.SequenceEqual([ManagedConsentTest.Resource]) || jwt.ValidTo <= jwt.IssuedAt ||
            jwt.ValidTo - jwt.IssuedAt > TimeSpan.FromSeconds(Lifetime))
        {
            return false;
        }
        var principal = result.ClaimsIdentity;
        return principal.Claims.GroupBy(claim => claim.Type).All(group => group.Count() == 1) &&
            principal.FindFirst(Claims.Subject)?.Value == MachineClientRules.Subject(context.Id) &&
            principal.FindFirst(MachineClientRules.IdentityType)?.Value == MachineClientRules.Machine &&
            principal.FindFirst(Claims.ClientId)?.Value == Client && principal.FindFirst(Claims.Private.Presenter)?.Value == Client &&
            principal.FindFirst(Claims.Scope)?.Value == ManagedConsentTest.ApiScope &&
            principal.FindFirst(Claims.Email) == null && principal.FindFirst(Claims.Name) == null &&
            principal.FindFirst(Claims.Private.TokenId)?.Value is { Length: > 0 } id &&
            observed.TryAdd(id, (jwt.IssuedAt, jwt.ValidTo));
    }

    /// <summary>Reconcile every successful response with one current grant-free native token and one issuance audit event.</summary>
    internal async Task VerifyAsync(int expected, CancellationToken token)
    {
        Assert.Equal(expected, observed.Count);
        await using var scope = context.Http.Environment.Issuer.Account.Journey.Lease.Runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = context.Id;
        var audience = await db.Set<ApiAudience>().Where(row => row.Resource == ManagedConsentTest.Resource)
            .Select(row => row.Id).SingleAsync(token);
        var markers = new HashSet<string>(StringComparer.Ordinal)
        {
            Revision, Scope + ManagedLoginRules.Digest(scopeId), Audience + ManagedLoginRules.Digest(audience)
        };
        var tokens = db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking().Where(row => row.Application!.Id == id);
        Assert.Equal(expected, await tokens.CountAsync(token));
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        await foreach (var row in tokens.AsAsyncEnumerable().WithCancellation(token))
        {
            Assert.True(observed.TryGetValue(row.Id!, out var proof));
            Assert.True(row.Type == TokenTypeIdentifiers.AccessToken && row.Status == Statuses.Valid &&
                row.Subject == MachineClientRules.Subject(id) && row.CreationDate == proof.Created && row.ExpirationDate == proof.Expires &&
                row.ReferenceId == null && row.Payload == null && row.RedemptionDate == null);
            var properties = await manager.GetPropertiesAsync(row, token);
            Assert.True(markers.SetEquals(properties.Keys) && properties.Values.All(value => value.ValueKind == JsonValueKind.True));
        }
        Assert.False(await tokens.AnyAsync(row => row.Authorization != null, token));
        var issuance = db.Set<SecurityAuditIntent>().Where(row => row.Event == Issued);
        Assert.Equal(expected, await issuance.CountAsync(token));
        var events = await issuance.Where(row => row.ActorId == id && row.TargetId == id && row.ActorType == MachineClientRules.Machine &&
            row.TargetType == Application && row.Outcome == Accepted).Select(row => row.Id).Take(expected + 1).ToArrayAsync(token);
        Assert.Equal(expected, events.Length);
        audits.UnionWith(events);
        Assert.Equal(expected, audits.Count);
    }
}
