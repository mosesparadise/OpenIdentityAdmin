using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Host.Tests.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.Host.Tests.Features.ManagedApplications;

/// <summary>Checks the keyed web code exchange and revalidation of its original native assertion and registration.</summary>
public sealed class KeyedWebTransportTests(AssertionSigningFixture fixture) : IClassFixture<AssertionSigningFixture>
{
    private const string Client = "signed-web-client";
    private const string OtherClient = "another-web-client";
    private const string Application = "permanent-web-id";
    private const string Callback = "https://web.example.test/callback";
    private const string BrowserOrigin = "https://web.example.test";
    private const string TokenPath = "/connect/token";
    private const string MediaType = "application/x-www-form-urlencoded";
    private const string VerifierAlias = "Code_Verifier";
    private const string Fragment = "#fragment";
    private const string Verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
    private const string Scope = "orders.read";
    private const string Code = "synthetic-code";
    private const string SampleProof = "synthetic-form-proof";
    private const string Fingerprint = "stored-public-key-fingerprint";
    private const int MaximumCodeLength = 4096;
    private const int MaximumVerifierLength = 128;
    private const long Observed = 159;
    private const long AssertionExpiry = 160;
    private const long CredentialExpiry = 200;
    private const long CredentialRevision = 3;
    private const long ApplicationRevision = 5;

    /// <summary>Only seven exact code fields establish signed web transport. The marker binds the originally posted grant and selected client.</summary>
    [Theory]
    [InlineData(WebCodeForm.Valid, true)]
    [InlineData(WebCodeForm.MaximumCode, true)]
    [InlineData(WebCodeForm.MaximumVerifier, true)]
    [InlineData(WebCodeForm.MissingVerifier, false)]
    [InlineData(WebCodeForm.ScopeInsteadOfCode, false)]
    [InlineData(WebCodeForm.RepeatedCallback, false)]
    [InlineData(WebCodeForm.VerifierAlias, false)]
    [InlineData(WebCodeForm.EmptyCode, false)]
    [InlineData(WebCodeForm.OversizeCode, false)]
    [InlineData(WebCodeForm.RelativeCallback, false)]
    [InlineData(WebCodeForm.FragmentCallback, false)]
    [InlineData(WebCodeForm.ShortVerifier, false)]
    [InlineData(WebCodeForm.LongVerifier, false)]
    [InlineData(WebCodeForm.InvalidVerifierCharacter, false)]
    [InlineData(WebCodeForm.MachineGrant, false)]
    [InlineData(WebCodeForm.BrowserOrigin, false)]
    public async Task Given_KeyedWebForm_When_NativeExtractionRuns_Then_OnlyExactCodeFieldsBindClientAndGrant(WebCodeForm variant, bool accepted)
    {
        var transaction = new OpenIddictServerTransaction { EndpointType = OpenIddictServerEndpointType.Token };
        var http = new DefaultHttpContext();
        var context = await ExtractAsync(http, transaction, variant, SampleProof);
        transaction.Request = new OpenIddictRequest { ClientId = Client, GrantType = OpenIddictConstants.GrantTypes.AuthorizationCode };
        Assert.Equal(!accepted, context.IsRejected);
        Assert.Equal(accepted ? null : OpenIddictConstants.Errors.InvalidRequest, context.Error);
        Assert.Equal(accepted, ManagedAssertionTransport.MatchesGrant(transaction, Client, OpenIddictConstants.GrantTypes.AuthorizationCode));
        Assert.False(NativeTokenTransport.Matches(transaction, Client));
        Assert.False(ManagedAssertionTransport.MatchesGrant(transaction, OtherClient, OpenIddictConstants.GrantTypes.AuthorizationCode));
        Assert.False(ManagedAssertionTransport.MatchesGrant(transaction, Client, OpenIddictConstants.GrantTypes.ClientCredentials));
        transaction.Request.GrantType = OpenIddictConstants.GrantTypes.ClientCredentials;
        Assert.False(ManagedAssertionTransport.MatchesGrant(transaction, Client, OpenIddictConstants.GrantTypes.AuthorizationCode));
        Assert.False(ManagedAssertionTransport.MatchesGrant(transaction, Client, OpenIddictConstants.GrantTypes.ClientCredentials));
    }

    /// <summary>Uses a genuinely verified RS256 proof and an explicit synthetic ledger receipt to test revalidation without connecting to a database.</summary>
    [Theory]
    [InlineData(WebReceiptState.Current, true)]
    [InlineData(WebReceiptState.MachineProfile, false)]
    [InlineData(WebReceiptState.BrowserProfile, false)]
    [InlineData(WebReceiptState.SharedSecretWeb, false)]
    [InlineData(WebReceiptState.OtherClient, false)]
    [InlineData(WebReceiptState.OtherApplication, false)]
    [InlineData(WebReceiptState.ApplicationRevised, false)]
    [InlineData(WebReceiptState.CredentialReplaced, false)]
    [InlineData(WebReceiptState.CredentialExpiryChanged, false)]
    [InlineData(WebReceiptState.PublicKeyChanged, false)]
    [InlineData(WebReceiptState.WatermarkAtProofExpiry, false)]
    [InlineData(WebReceiptState.MutatedAssertion, false)]
    [InlineData(WebReceiptState.MutatedPrincipal, false)]
    [InlineData(WebReceiptState.ReplacedRequest, false)]
    [InlineData(WebReceiptState.LostReceipt, false)]
    [InlineData(WebReceiptState.GrantChanged, false)]
    [InlineData(WebReceiptState.OriginAdded, false)]
    public async Task Given_NativeSignedWebProof_When_RegistrationRechecked_Then_OnlyOriginalReceiptCanAuthorizeCodeExchange(WebReceiptState state, bool expected)
    {
        var http = new DefaultHttpContext();
        var validation = await ExtractSignedRequestAsync(http);
        var transaction = validation.Transaction;
        await using var storage = new StorageRequestProbe();
        var request = new ProtocolStorageRequest(storage.Clock, TestContext.Current.CancellationToken);
        var actual = await request.RunAsync(storage.Factory, async (_, _) =>
        {
            var receipt = await CaptureReceiptAsync(validation);
            var original = Registration();
            Assert.True(receipt.MatchesWeb(transaction, original));
            Assert.True(NativeTokenTransport.MatchesRegistration(transaction, original));
            ChangeNativeState(state, transaction, http, validation);
            return NativeTokenTransport.MatchesRegistration(transaction, Registration(state));
        });
        Assert.Equal(expected, actual);
    }

    /// <summary>Verifies the signature and extracts the original HTTPS form into the native server transaction.</summary>
    private async Task<OpenIddictServerEvents.ValidateTokenContext> ExtractSignedRequestAsync(DefaultHttpContext http)
    {
        var payload = AssertionSigningFixture.Payload.Replace(AdministratorProtocolIdentity.ClientId, Client, StringComparison.Ordinal);
        var validation = await fixture.ContextAsync(payload);
        Assert.True(validation.TokenValidationResult!.IsValid);
        var transaction = validation.Transaction;
        transaction.EndpointType = OpenIddictServerEndpointType.Token;
        transaction.Options = new()
        {
            Issuer = new Uri(AssertionSigningFixture.Issuer),
            TimeProvider = new ReceiptClock()
        };
        var context = await ExtractAsync(http, transaction, WebCodeForm.Valid, validation.Token);
        Assert.False(context.IsRejected);
        transaction.Request = Request(validation.Token);
        return validation;
    }

    /// <summary>Claims the native signature result and binds the synthetic persisted observation to this request.</summary>
    private static async Task<ManagedAssertionReceipt> CaptureReceiptAsync(OpenIddictServerEvents.ValidateTokenContext validation)
    {
        var transaction = validation.Transaction;
        var capture = new ManagedAssertionCapture();
        await capture.HandleAsync(validation);
        Assert.False(validation.IsRejected);
        var proof = Assert.IsType<ClientAssertionProof>(transaction.GetProperty<ClientAssertionProof>(typeof(ManagedAssertionCapture).FullName!));
        var authentication = new OpenIddictServerEvents.ProcessAuthenticationContext(transaction)
        {
            ClientAssertion = validation.Token,
            ClientAssertionType = OpenIddictConstants.ClientAssertionTypes.JwtBearer,
            ClientAssertionPrincipal = validation.Principal
        };
        Assert.True(proof.Claim(authentication));
        var stored = new ApplicationAssertionReceipt(Application, ApplicationRevision, CredentialRevision, Fingerprint, Observed, AssertionExpiry, CredentialExpiry);
        var receipt = new ManagedAssertionReceipt(authentication, proof, stored);
        transaction.SetProperty(typeof(ManagedAssertionReceipt).FullName!, receipt);
        return receipt;
    }

    /// <summary>Keeps an exact public fingerprint and varies one observed registration field at a time.</summary>
    private static ManagedRegistration Registration(WebReceiptState state = WebReceiptState.Current) =>
        new(state == WebReceiptState.OtherApplication ? OtherClient : Application, state == WebReceiptState.OtherClient ? OtherClient : Client,
            state == WebReceiptState.ApplicationRevised ? ApplicationRevision + 1 : ApplicationRevision,
            state == WebReceiptState.CredentialReplaced ? CredentialRevision + 1 : CredentialRevision,
            state == WebReceiptState.CredentialExpiryChanged ? CredentialExpiry + 1 : CredentialExpiry,
            state == WebReceiptState.WatermarkAtProofExpiry ? AssertionExpiry : Observed, [Callback], state switch
            {
                WebReceiptState.MachineProfile => ApplicationKeyApproval.MachineProfile,
                WebReceiptState.BrowserProfile => ApplicationEditorRules.BrowserProfile,
                WebReceiptState.SharedSecretWeb => ApplicationEditorRules.Profile,
                _ => ApplicationKeyApproval.WebProfile
            })
        {
            KeyFingerprint = state == WebReceiptState.PublicKeyChanged ? OtherClient : Fingerprint
        };

    /// <summary>Changes native state only after proving the original transport and receipt match.</summary>
    private static void ChangeNativeState(WebReceiptState state, OpenIddictServerTransaction transaction, HttpContext http,
        OpenIddictServerEvents.ValidateTokenContext validation)
    {
        switch (state)
        {
            case WebReceiptState.MutatedAssertion:
                transaction.Request!.ClientAssertion = SampleProof;
                break;
            case WebReceiptState.MutatedPrincipal:
                ((ClaimsIdentity)validation.Principal!.Identity!).AddClaim(new Claim(ClaimTypes.Name, OtherClient));
                break;
            case WebReceiptState.ReplacedRequest:
                transaction.Request = Request(validation.Token);
                break;
            case WebReceiptState.LostReceipt:
                transaction.SetProperty<ManagedAssertionReceipt>(typeof(ManagedAssertionReceipt).FullName!, null);
                break;
            case WebReceiptState.GrantChanged:
                transaction.Request!.GrantType = OpenIddictConstants.GrantTypes.ClientCredentials;
                break;
            case WebReceiptState.OriginAdded:
                http.Request.Headers.Origin = BrowserOrigin;
                break;
        }
    }

    /// <summary>Creates the extracted parameters carried by the original signed web request.</summary>
    private static OpenIddictRequest Request(string proof) => new()
    {
        ClientId = Client,
        GrantType = OpenIddictConstants.GrantTypes.AuthorizationCode,
        Code = Code,
        CodeVerifier = Verifier,
        RedirectUri = Callback,
        ClientAssertion = proof,
        ClientAssertionType = OpenIddictConstants.ClientAssertionTypes.JwtBearer
    };

    /// <summary>Runs the native transport selector against real form-encoded bytes at the canonical HTTPS endpoint.</summary>
    private static async Task<OpenIddictServerEvents.ProcessRequestContext> ExtractAsync(DefaultHttpContext http,
        OpenIddictServerTransaction transaction, WebCodeForm variant, string proof)
    {
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Method = HttpMethods.Post;
        http.Request.ContentType = MediaType;
        http.Request.Path = TokenPath;
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = TokenPath;
        if (variant == WebCodeForm.BrowserOrigin)
        {
            http.Request.Headers.Origin = BrowserOrigin;
        }
        using var form = new FormUrlEncodedContent(Fields(variant, proof));
        using var body = new MemoryStream(await form.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        http.Request.Body = body;
        http.Request.ContentLength = body.Length;
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(http.Request);
        var context = new OpenIddictServerEvents.ProcessRequestContext(transaction);
        Assert.True(await NativeTokenTransport.TryHandleAsync(context));
        return context;
    }

    /// <summary>Constructs independent case, length, callback, grant and cardinality variations.</summary>
    private static List<KeyValuePair<string, string>> Fields(WebCodeForm variant, string proof)
    {
        List<KeyValuePair<string, string>> fields =
        [
            new(OpenIddictConstants.Parameters.GrantType, variant == WebCodeForm.MachineGrant ? OpenIddictConstants.GrantTypes.ClientCredentials : OpenIddictConstants.GrantTypes.AuthorizationCode),
            new(OpenIddictConstants.Parameters.ClientId, Client),
            new(OpenIddictConstants.Parameters.ClientAssertion, proof),
            new(OpenIddictConstants.Parameters.ClientAssertionType, OpenIddictConstants.ClientAssertionTypes.JwtBearer),
            new(variant == WebCodeForm.ScopeInsteadOfCode ? OpenIddictConstants.Parameters.Scope : OpenIddictConstants.Parameters.Code, variant switch
            {
                WebCodeForm.EmptyCode => string.Empty, WebCodeForm.OversizeCode => new string('a', MaximumCodeLength + 1),
                WebCodeForm.MaximumCode => new string('a', MaximumCodeLength), WebCodeForm.ScopeInsteadOfCode => Scope, _ => Code
            }),
            new(OpenIddictConstants.Parameters.RedirectUri, variant switch
            {
                WebCodeForm.RelativeCallback => TokenPath, WebCodeForm.FragmentCallback => Callback + Fragment, _ => Callback
            })
        ];
        if (variant != WebCodeForm.MissingVerifier)
        {
            fields.Add(new(variant == WebCodeForm.VerifierAlias ? VerifierAlias : OpenIddictConstants.Parameters.CodeVerifier, variant switch
            {
                WebCodeForm.ShortVerifier => Verifier[..^1],
                WebCodeForm.LongVerifier => new string('a', MaximumVerifierLength + 1),
                WebCodeForm.MaximumVerifier => new string('~', MaximumVerifierLength),
                WebCodeForm.InvalidVerifierCharacter => Verifier + ' ',
                _ => Verifier
            }));
        }
        if (variant == WebCodeForm.RepeatedCallback)
        {
            fields.Add(new(OpenIddictConstants.Parameters.RedirectUri, Callback));
        }
        return fields;
    }

    /// <summary>Fixes assertion time one second before the original expiry to test the exact registration watermark.</summary>
    private sealed class ReceiptClock : TimeProvider
    {
        /// <summary>Returns the same bounded instant for each receipt and publication check.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Observed);
    }
}

/// <summary>Names the independently varied native code exchange form properties.</summary>
public enum WebCodeForm
{
    Valid, MaximumCode, MaximumVerifier, MissingVerifier, ScopeInsteadOfCode, RepeatedCallback, VerifierAlias,
    EmptyCode, OversizeCode, RelativeCallback, FragmentCallback, ShortVerifier, LongVerifier, InvalidVerifierCharacter, MachineGrant, BrowserOrigin
}

/// <summary>Names the separate signed proof, transaction and registration drift cases.</summary>
public enum WebReceiptState
{
    Current, MachineProfile, BrowserProfile, SharedSecretWeb, OtherClient, OtherApplication, ApplicationRevised, CredentialReplaced,
    CredentialExpiryChanged, PublicKeyChanged, WatermarkAtProofExpiry, MutatedAssertion, MutatedPrincipal, ReplacedRequest, LostReceipt, GrantChanged, OriginAdded
}
