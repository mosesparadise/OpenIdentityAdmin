using System.Security.Cryptography;
using System.Text;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Client;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Owns one immutable deployment trust relationship. No discovery, userinfo or caller-controlled destinations.</summary>
internal sealed class FederationProfile(Uri local, Uri issuer, Uri authorization, Uri token, string client, string secret,
    RsaSecurityKey verification, byte[] state)
{
    private const string Separator = "|";
    private const string Section = "Federation";
    private const string Enabled = "Enabled";
    private const string IssuerSetting = "Issuer";
    private const string TokenSetting = "TokenEndpoint";
    private const string AuthorizationSetting = "AuthorizationEndpoint";
    private const string StateSetting = "StateKey";
    private const string SigningSetting = "SigningPublicKey";
    private const string ClientSetting = "ClientId";
    private const string SecretSetting = "ClientSecret";
    private const int MaximumClient = 128;
    private const int MaximumValue = 512;
    private const int KeyLength = 32;
    internal const string Start = "/account/external", Callback = "/account/external/callback";
    internal const string Management = "?manage=1";
    internal const string Registration = "ordinary-oidc";
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);
    internal Uri Local => local;
    internal Uri Issuer => issuer;
    internal Uri Authorization => authorization;
    internal string Client => client;
    private const string ReviewPurpose = "external/confirmation/v1";
    internal string ReviewBinding => Convert.ToHexString(HMACSHA256.HashData(Derive(ReviewPurpose).Key, verification.Parameters.Modulus!));
    private string Binding => issuer.AbsoluteUri + Separator + client;

    /// <summary>Requires canonical HTTPS provider paths under one approved DNS authority, a pinned public key and separate state secret.</summary>
    internal static FederationProfile? Read(IConfiguration config, Uri? local)
    {
        const int MinimumBits = 2048, MaximumBits = 4096;
        var section = config.GetSection(Section);
        if (!section.Exists() || bool.TryParse(section[Enabled], out var enabled) && !enabled)
        {
            return null;
        }
        try
        {
            var provider = Address(section[IssuerSetting]);
            var authorize = Address(section[AuthorizationSetting]);
            var exchange = Address(section[TokenSetting]);
            var key = Convert.FromBase64String(section[StateSetting] ?? string.Empty);
            using var rsa = RSA.Create();
            var encoded = Convert.FromBase64String(section[SigningSetting] ?? string.Empty);
            rsa.ImportSubjectPublicKeyInfo(encoded, out var length);
            if (!enabled || local is null || local.Host == provider.Host || provider.Authority != authorize.Authority ||
                provider.Authority != exchange.Authority || authorize == exchange || key.Length != KeyLength ||
                key.AsSpan().IndexOfAnyExcept((byte)0) < 0 || length != encoded.Length || rsa.KeySize is < MinimumBits or > MaximumBits ||
                section[ClientSetting] is not { Length: > 0 and <= MaximumClient } id || !Printable(id) ||
                section[SecretSetting] is not { Length: >= KeyLength and <= MaximumValue } password || !Printable(password) ||
                password == section[StateSetting])
            {
                throw new IssuerProtectionException();
            }
            return new(local, provider, authorize, exchange, id, password, new(rsa.ExportParameters(false)), key);
        }
        catch (Exception error) when (error is FormatException or CryptographicException or ArgumentException)
        {
            throw new IssuerProtectionException();
        }
    }

    /// <summary>Accepts literal operator URLs only. Require external egress filtering at the deployment boundary.</summary>
    private static Uri Address(string? value) =>
        value is { Length: > 0 and <= MaximumValue } && Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.HostNameType == UriHostNameType.Dns && uri.Host.Contains('.') &&
        !uri.IsLoopback && !uri.Host.EndsWith('.') && uri.UserInfo.Length + uri.Query.Length + uri.Fragment.Length == 0 &&
        uri.AbsoluteUri == value && Printable(value) ? uri : throw new IssuerProtectionException();

    /// <summary>Rejects ambiguous whitespace and non-ASCII configuration values.</summary>
    private static bool Printable(string value) => value.All(character => character is >= '!' and <= '~');

    /// <summary>Separates state signing and encryption by purpose, issuer and registration across all replicas.</summary>
    internal SymmetricSecurityKey Derive(string purpose) => new(HKDF.DeriveKey(HashAlgorithmName.SHA256, state, KeyLength,
        info: Encoding.UTF8.GetBytes(purpose + Separator + local.AbsoluteUri + Separator + Binding)));

    /// <summary>Restricts both halves of the native negotiation to the one permitted code flow.</summary>
    internal OpenIddictClientRegistration CreateRegistration()
    {
        var metadata = new OpenIddictConfiguration
        {
            Issuer = issuer,
            AuthorizationResponseIssParameterSupported = true,
            AuthorizationEndpoint = authorization,
            TokenEndpoint = token,
            SigningKeys = { verification },
            GrantTypesSupported = { OpenIddictConstants.GrantTypes.AuthorizationCode },
            ResponseTypesSupported = { OpenIddictConstants.ResponseTypes.Code },
            ResponseModesSupported = { OpenIddictConstants.ResponseModes.Query },
            ScopesSupported = { OpenIddictConstants.Scopes.OpenId },
            CodeChallengeMethodsSupported = { OpenIddictConstants.CodeChallengeMethods.Sha256 },
            TokenEndpointAuthMethodsSupported = { OpenIddictConstants.ClientAuthenticationMethods.ClientSecretBasic }
        };
        var registration = new OpenIddictClientRegistration
        {
            RegistrationId = Registration,
            Issuer = issuer,
            Configuration = metadata,
            ClientId = client,
            ClientSecret = secret,
            RedirectUri = new Uri(local, Callback),
            DisablePushedAuthorizationRequests = true
        };
        registration.GrantTypes.UnionWith(metadata.GrantTypesSupported);
        registration.ResponseTypes.UnionWith(metadata.ResponseTypesSupported);
        registration.ResponseModes.UnionWith(metadata.ResponseModesSupported);
        registration.Scopes.UnionWith(metadata.ScopesSupported);
        registration.CodeChallengeMethods.UnionWith(metadata.CodeChallengeMethodsSupported);
        registration.ClientAuthenticationMethods.UnionWith(metadata.TokenEndpointAuthMethodsSupported);
        registration.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
        registration.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
        return registration;
    }
}
