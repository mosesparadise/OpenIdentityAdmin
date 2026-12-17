using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises the confidential web registration from administrator enrollment to an approved user's signed tokens and the orders API.</summary>
[Collection("administrator-bootstrap")]
public sealed class KeyedWebJourneyTests(BootstrapFixture fixture)
{
    private const string Client = "orders-web-with-key";
    private const string Display = "Orders portal";
    private const string Callback = "https://orders-web.example.test/account/callback";
    private const string UpdatedCallback = "https://orders-web.example.test/account/updated";
    private const string Register = "/bff/api/v1/applications/web-key-registrations";
    private const string Profile = "managed-web-key-v1";
    private const string Requested = "email openid orders.read";

    /// <summary>A fresh client proof authenticates the web application while S256, user MFA and consent govern the authorization code on each provider.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_KeyedWebApplication_When_ExchangingAnApprovedCode_Then_OnlyItsCurrentKeyAuthenticatesTheUser(string provider)
    {
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true, configureIssuer: ManagedOfflineTests.Enable, clock: new FactorClock(TimeProvider.System));
        using var initial = new NativeAssertionMaterial();
        using var replacement = new NativeAssertionMaterial();
        var expiry = http.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture);
        var app = await RegisterAsync(http, initial, expiry);
        var test = new ManagedCacheTestContext(http, app.Id, Client, Callback, secret: null);
        await ManagedConsentTest.SeedAsync(test);
        await ManagedConsentTest.EmailAsync(test, ManagedConsentTest.Address, verified: true);
        var first = new ManagedTokenFlow(test, Requested);
        await first.ApproveAsync();
        var code = await first.CodeAsync();
        var identifier = Guid.NewGuid().ToString();
        await IssuedAsync(test, first, code, Sign(initial, http, identifier));
        var rotated = await KeyedApplicationTest.RotateAsync(http, app, replacement, expiry);
        test = await UpdateCallbackAsync(http, app.Id, rotated.Version, rotated.Credential);
        var second = new ManagedTokenFlow(test, Requested);
        await second.ApproveAsync();
        var next = await second.CodeAsync();
        await RefusedAsync(second, next, Sign(initial, http), OpenIddictConstants.Errors.InvalidClient);
        await RefusedAsync(second, next, Sign(replacement, http, identifier), OpenIddictConstants.Errors.InvalidClient);
        await IssuedAsync(test, second, next, Sign(replacement, http));
        await RefusedAsync(second, next, Sign(replacement, http), OpenIddictConstants.Errors.InvalidGrant);
        await new ManagedPreapprovalEvidence(test).KeyedAsync(() => Sign(replacement, http));
        await OfflineAsync(test, replacement);
    }

    /// <summary>Return to explicit consent and use a new private-key assertion for each confidential exchange.</summary>
    private static async Task OfflineAsync(ManagedCacheTestContext test, NativeAssertionMaterial material)
    {
        const string request = "openid offline_access";
        foreach (var mode in new[] { ConsentRules.Explicit, ConsentRules.Offline })
        {
            var review = await new ManagedPreapprovalEvidence(test).PreviewAsync(mode, []);
            using var confirmed = await review();
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        }
        var journey = test.Http.Environment.Issuer.Account.Journey;
        var accepted = await IssuerContinuationProviderFixture.AcceptedCodesAsync(journey);
        await FactorOracle.PrepareUnusedCodeAsync(journey.Seed, accepted.ToHashSet(StringComparer.Ordinal), TestContext.Current.CancellationToken);
        var flow = new ManagedTokenFlow(test, request);
        await flow.CacheAsync(OpenIddictConstants.PromptValues.Consent);
        using var decision = await ManagedHumanHttp.DecideAsync(test, await flow.ConsentAsync(), offline: true);
        await ManagedTokenFlow.ResumeRedirectAsync(test, decision, flow.Resume);
        using var code = await flow.ExchangeAsync(await flow.CodeAsync(), assertion: Sign(material, test.Http));
        Assert.Equal(HttpStatusCode.OK, code.StatusCode);
        using var initial = JsonDocument.Parse(await code.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var refresh = initial.RootElement.GetProperty(OpenIddictConstants.Parameters.RefreshToken).GetString()!;
        using var exchange = await flow.RefreshAsync(refresh, assertion: Sign(material, test.Http));
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        using var renewed = JsonDocument.Parse(await exchange.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var next = renewed.RootElement.GetProperty(OpenIddictConstants.Parameters.RefreshToken).GetString()!;
        Assert.True(refresh != next);
        using var surrender = await RevocationEvidence.SendAsync(test.Http.IssuerClient, test.ClientIdentifier, next, assertion: Sign(material, test.Http));
        await RevocationEvidence.EmptyAsync(surrender);
        using var denied = await flow.RefreshAsync(next, assertion: Sign(material, test.Http));
        await ManagedTokenEvidence.ErrorAsync(denied, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
        await RevocationEvidence.AuditAsync(test, family: true);
    }

    /// <summary>Updates the registered callback with its current version and carries the saved callback into the next user-authorized exchange.</summary>
    private static async Task<ManagedCacheTestContext> UpdateCallbackAsync(ApplicationHttpFixture http, string id, string version, ApplicationCredentialMetadata credential)
    {
        var edit = new ApplicationEdit(Display, [UpdatedCallback]);
        using var result = await http.UpdateAsync(id, JsonSerializer.Serialize(edit, JsonSerializerOptions.Web), version);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        var saved = await result.Content.ReadFromJsonAsync<ApplicationDetails>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(saved);
        Assert.Equal(Profile, saved.Profile);
        Assert.Equal(credential, saved.Credential);
        Assert.Equal(UpdatedCallback, Assert.Single(saved.RedirectUris));
        return new(http, id, Client, UpdatedCallback, secret: null);
    }

    /// <summary>Registers only public key material and verifies the authorized response's identity, exact callback, and credential expiry.</summary>
    private static async Task<ApplicationDetails> RegisterAsync(ApplicationHttpFixture http, NativeAssertionMaterial material, string expiry)
    {
        var input = new ApplicationKeyWebCreate(new(Client, Display, [Callback], expiry), KeyedApplicationTest.PublicKey(material));
        using var created = await http.CatalogueAsync(HttpMethod.Post, Register, JsonSerializer.Serialize(input, JsonSerializerOptions.Web),
            direct: false, csrf: await http.TokenAsync());
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var app = await created.Content.ReadFromJsonAsync<ApplicationDetails>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(app);
        Assert.Equal(Profile, app.Profile);
        Assert.Equal(Client, app.ClientId);
        Assert.Equal(Callback, Assert.Single(app.RedirectUris));
        Assert.Equal(expiry, app.Credential!.ExpiresAt.ToString(ApplicationEditorRules.ExpiryFormat, CultureInfo.InvariantCulture));
        return app;
    }

    /// <summary>Signs with the client's disposable key and the real issuer selected by this fixture.</summary>
    private static string Sign(NativeAssertionMaterial key, ApplicationHttpFixture http, string? id = null) =>
        key.Sign(http.Now.ToUnixTimeSeconds(), id, audience: http.Environment.Profile.Issuer.AbsoluteUri, clientId: Client);

    /// <summary>Checks the original user, signed claims and resource audience, then uses the access token at UserInfo and the shipped API.</summary>
    private static async Task IssuedAsync(ManagedCacheTestContext test, ManagedTokenFlow flow, string code, string assertion)
    {
        using var exchange = await flow.ExchangeAsync(code, assertion: assertion);
        Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
        using var body = JsonDocument.Parse(await exchange.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var interaction = Assert.Single((await test.SnapshotAsync(applicationOnly: true)).Interactions, row => row.RequestId == flow.RequestId);
        var subject = Assert.IsType<string>(interaction.UserId);
        await ManagedTokenOracle.ValidateAsync(test, flow, body.RootElement, subject, applicationOnly: true, multipleFlows: true,
            projection: new(Requested, ManagedConsentTest.Resource, ManagedConsentTest.Address, true));
        var access = body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!;
        using var userInfo = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.RequireAsync(userInfo, subject, ManagedConsentTest.Address, verified: true);
        var issuer = test.Http.Environment.Profile.Issuer;
        var keys = await ManagedIdentityTokenOracle.ReadKeysAsync(test.Http.IssuerClient, issuer);
        await OrdersResourceTest.RequireAsync(access, issuer.AbsoluteUri, keys.GetSigningKeys(), test.Http.Environment.Issuer.Account.Journey.Clock);
    }

    /// <summary>Requires a native OAuth refusal for an old key, used assertion identifier, or already redeemed code.</summary>
    private static async Task RefusedAsync(ManagedTokenFlow flow, string code, string assertion, string expectedError)
    {
        using var result = await flow.ExchangeAsync(code, assertion: assertion);
        Assert.True(result.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized);
        using var body = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(expectedError, body.RootElement.GetProperty(OpenIddictConstants.Parameters.Error).GetString());
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.AccessToken, out _));
    }
}
