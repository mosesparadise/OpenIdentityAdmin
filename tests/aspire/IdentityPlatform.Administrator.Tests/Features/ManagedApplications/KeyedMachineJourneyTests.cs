using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises the installed HTTPS issuer, protected key management and a real resource server using separate client and issuer keys.</summary>
[Collection("administrator-bootstrap")]
public sealed class KeyedMachineJourneyTests(BootstrapFixture fixture)
{
    private const string Client = "keyed-orders-indexer";
    private const string Display = "Order indexing service";
    private const string Registration = "/bff/api/v1/applications/machine-key-registrations";
    private const string TokenEndpoint = "/connect/token";
    private const string KeyProfile = "managed-machine-key-v1";
    private const string Access = "access_token";
    private const string Error = "error";

    /// <summary>Registers and rotates using the protected API, redeems two independent proofs and validates an access token at the sample API.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_KeyedMachine_When_ExchangingThenRotating_Then_OnlyFreshCurrentProofsReachTheApi(string provider)
    {
        var boundary = new KeyedPublicationDeadline();
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true, configureIssuer: boundary.Configure, clock: new FactorClock(boundary));
        using var initial = new NativeAssertionMaterial();
        using var replacement = new NativeAssertionMaterial();
        var expiry = http.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var create = new ApplicationKeyMachineCreate(new(Client, Display, expiry), KeyedApplicationTest.PublicKey(initial));
        using var created = await http.CatalogueAsync(HttpMethod.Post, Registration, JsonSerializer.Serialize(create, JsonSerializerOptions.Web),
            direct: false, csrf: await http.TokenAsync());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var application = await created.Content.ReadFromJsonAsync<ApplicationDetails>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(application);
        Assert.Equal(KeyProfile, application.Profile);
        var test = new ManagedCacheTestContext(http, application.Id, Client, string.Empty, string.Empty);
        await ManagedConsentTest.SeedAsync(test, machine: true);
        var id = Guid.NewGuid().ToString();
        var signed = Sign(http, initial, id);
        await RequireIssuedAsync(http, signed, application.Id);
        await RequireInvalidAsync(http, signed);
        await KeyedApplicationTest.RotateAsync(http, application, replacement, expiry);
        await RequireInvalidAsync(http, Sign(http, initial));
        await RequireInvalidAsync(http, Sign(http, replacement, id));
        await RequireIssuedAsync(http, Sign(http, replacement), application.Id);
        boundary.Arm();
        using var delayed = await ExchangeAsync(http, Sign(http, replacement));
        await ManagedCacheTestContext.UnavailableAsync(delayed);
        Assert.True(boundary.Advanced);
        await ManagedRetirementRaceTests.RetireAsync(test);
        await RequireInvalidAsync(http, Sign(http, replacement));
    }

    /// <summary>Uses the current fixture time, the real canonical issuer and an optional retained request identifier.</summary>
    private static string Sign(ApplicationHttpFixture http, NativeAssertionMaterial material, string? id = null) =>
        material.Sign(http.Now.ToUnixTimeSeconds(), id, audience: http.IssuerClient.BaseAddress!.AbsoluteUri, clientId: Client);

    /// <summary>Uses the registered machine client ID and a single assigned resource scope over the actual token endpoint.</summary>
    private static async Task<HttpResponseMessage> ExchangeAsync(ApplicationHttpFixture http, string signed)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            [OpenIddictConstants.Parameters.GrantType] = OpenIddictConstants.GrantTypes.ClientCredentials,
            [OpenIddictConstants.Parameters.ClientId] = Client,
            [OpenIddictConstants.Parameters.Scope] = ManagedConsentTest.ApiScope,
            [OpenIddictConstants.Parameters.ClientAssertionType] = OpenIddictConstants.ClientAssertionTypes.JwtBearer,
            [OpenIddictConstants.Parameters.ClientAssertion] = signed
        });
        return await http.IssuerClient.PostAsync(TokenEndpoint, form, TestContext.Current.CancellationToken);
    }

    /// <summary>Requires the signed token to pass the sample resource server and its independent claims oracle.</summary>
    private static async Task RequireIssuedAsync(ApplicationHttpFixture http, string signed, string id)
    {
        using var result = await ExchangeAsync(http, signed);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var body = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        await MachineClientProtocol.VerifyAsync(http.IssuerClient, body.RootElement.GetProperty(Access).GetString()!, id);
    }

    /// <summary>Confirms a formatted native authentication refusal after reuse or replacement.</summary>
    private static async Task RequireInvalidAsync(ApplicationHttpFixture http, string signed)
    {
        using var result = await ExchangeAsync(http, signed);
        Assert.True(result.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized);
        using var body = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(OpenIddictConstants.Errors.InvalidClient, body.RootElement.GetProperty(Error).GetString());
    }
}
