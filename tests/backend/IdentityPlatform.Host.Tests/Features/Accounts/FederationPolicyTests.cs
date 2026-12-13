using System.Security.Cryptography;
using IdentityPlatform.AuthServer.Features.Accounts.Federation;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Exercises the fixed trust contract and exact identity boundaries without using an external network.</summary>
public sealed class FederationPolicyTests
{
    private const string ClientSetting = "Federation:ClientId";
    private const string StateSetting = "Federation:StateKey";
    private const string SecretSetting = "Federation:ClientSecret";
    private const string SigningSetting = "Federation:SigningPublicKey";
    private const string IssuerSetting = "Federation:Issuer";
    private const string AuthorizeSetting = "Federation:AuthorizationEndpoint";
    private const string Switch = "Federation:Enabled";
    private const string Enabled = "true";
    private const int KeyBits = 2048;
    private const int KeyBytes = 32;
    private const string Provider = "https://id.example.test/", Authorization = "https://id.example.test/authorize";
    private const string Exchange = "https://id.example.test/token", TokenEndpoint = "Federation:TokenEndpoint";
    private const string Alternate = "https://other.example.test/", First = "Subject", Second = "subject";
    private static readonly Uri Local = new("https://issuer.example.test/");

    /// <summary>Disabled hosts expose no provider. Enabled hosts require working ordinary accounts and explicit trust.</summary>
    [Fact]
    public void Given_AnOptionalProvider_When_Starting_Then_OnlyExplicitCompleteConfigurationIsAccepted()
    {
        Assert.Null(FederationProfile.Read(new ConfigurationBuilder().Build(), Local));
        var settings = Valid();
        Assert.Throws<IssuerProtectionException>(() => FederationProfile.Read(settings, null));
        var profile = FederationProfile.Read(settings, Local)!;
        var registration = profile.CreateRegistration();
        Assert.Equal(new Uri(Authorization), registration.Configuration!.AuthorizationEndpoint);
        Assert.Equal(new Uri(Exchange), registration.Configuration.TokenEndpoint);
        Assert.Single(registration.Configuration.SigningKeys);
        Assert.Equal("openid", Assert.Single(registration.Scopes));
        Assert.Equal("S256", Assert.Single(registration.CodeChallengeMethods));
        settings[StateSetting] = settings[SecretSetting];
        Assert.Throws<IssuerProtectionException>(() => FederationProfile.Read(settings, Local));
    }

    /// <summary>Rejects ambiguous, non-HTTPS, foreign, loopback and caller-parametrized token destinations.</summary>
    [Theory]
    [InlineData("http://id.example.test/token")]
    [InlineData("https://id.example.test/token?where=other")]
    [InlineData("https://id.example.test/token#target")]
    [InlineData("https://guest@id.example.test/token")]
    [InlineData("https://other.example.test/token")]
    [InlineData("https://127.0.0.1/token")]
    [InlineData("https://id.example.test/authorize")]
    public void Given_AFixedAuthority_When_TheExchangeDestinationIsInvalid_Then_StartupFailsSafely(string endpoint)
    {
        var config = Valid();
        config[TokenEndpoint] = endpoint;
        Assert.Throws<IssuerProtectionException>(() => FederationProfile.Read(config, Local));
    }

    /// <summary>Two subjects that compare equal in a database collation cannot share a provider login.</summary>
    [Fact]
    public void Given_AProviderSubject_When_CaseOrIssuerChanges_Then_TheLinkIsDistinct()
    {
        var key = FederationIdentity.Digest(new Uri(Provider), First);
        Assert.NotEqual(key, FederationIdentity.Digest(new Uri(Provider), Second));
        Assert.NotEqual(key, FederationIdentity.Digest(new Uri(Alternate), First));
    }

    /// <summary>Rejects modified or stale account-change confirmations and cross-registration substitution.</summary>
    [Fact]
    public void Given_AReview_When_TheRegistrationChanges_Then_TheOriginalProofCannotBeReused()
    {
        var config = Valid();
        var keys = new EphemeralDataProtectionProvider();
        var clock = new ReviewClock();
        var original = new ReviewProtection(keys, FederationProfile.Read(config, Local)!, clock);
        var response = new Microsoft.AspNetCore.Http.DefaultHttpContext().Response;
        var sealedForm = original.Seal(response, First, null);
        var binding = response.Headers.SetCookie.ToString().Split(';')[0].Split('=')[1];
        Assert.Null(original.Open(sealedForm, Second));
        Assert.NotNull(original.Open(sealedForm, binding));
        Assert.Null(original.Open(Second, binding));
        config[ClientSetting] = Second;
        var next = new ReviewProtection(keys, FederationProfile.Read(config, Local)!, TimeProvider.System);
        Assert.Null(next.Open(sealedForm, binding));
        clock.Now += FederationProfile.Lifetime;
        Assert.Null(original.Open(sealedForm, binding));
    }

    private sealed class ReviewClock : TimeProvider
    {
        internal DateTimeOffset Now
        {
            get; set;
        } = DateTimeOffset.UtcNow;

        /// <summary>Advances to the exact review boundary without waiting.</summary>
        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>Generates fresh ephemeral test material for each configuration under review.</summary>
    private static IConfigurationRoot Valid()
    {
        using var rsa = RSA.Create(KeyBits);
        return new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [Switch] = Enabled,
            [IssuerSetting] = Provider,
            [AuthorizeSetting] = Authorization,
            [TokenEndpoint] = Exchange,
            [ClientSetting] = First,
            [SecretSetting] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes)),
            [StateSetting] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes)),
            [SigningSetting] = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo())
        }).Build();
    }
}
