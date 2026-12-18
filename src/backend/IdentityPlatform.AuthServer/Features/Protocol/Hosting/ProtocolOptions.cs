using IdentityPlatform.AuthServer.Features.Pilot;
using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Hosting;

/// <summary>Composes a single native server's explicit profile union without enabling absent profile capabilities.</summary>
internal static class ProtocolOptions
{
    internal const string AuthorizePath = "/connect/authorize";
    internal const string TokenPath = "/connect/token";
    internal const string UserInfoPath = "/connect/userinfo";
    internal const string KeysPath = "/connect/jwks";
    internal const string ParPath = "/connect/par";

    private const string TokenAlgorithms = "token_endpoint_auth_signing_alg_values_supported";
    private const string ParAlgorithms = "pushed_authorization_request_endpoint_auth_signing_alg_values_supported";

    /// <summary>Advertise the narrower credential policies of the administrator and managed routes after native defaults.</summary>
    internal static void AddProfileDiscovery(this OpenIddictServerBuilder server, bool managed)
    {
        server.RegisterClaims(AdministratorPrincipal.SessionId, OpenIddictConstants.Claims.AuthenticationMethodReference);
        server.AddEventHandler<OpenIddictServerEvents.HandleConfigurationRequestContext>(handler => handler.UseInlineHandler(context =>
        {
            var algorithms = System.Text.Json.JsonSerializer.SerializeToElement(new[] { Microsoft.IdentityModel.Tokens.SecurityAlgorithms.RsaSha256 });
            context.Metadata[TokenAlgorithms] = algorithms;
            context.Metadata[ParAlgorithms] = algorithms;
            var pushed = context.PushedAuthorizationEndpointAuthenticationMethods;
            pushed.Clear();
            pushed.Add(OpenIddictConstants.ClientAuthenticationMethods.PrivateKeyJwt);
            if (managed)
            {
                pushed.Add(OpenIddictConstants.ClientAuthenticationMethods.ClientSecretBasic);
                context.DeviceAuthorizationEndpointAuthenticationMethods.Clear();
                context.DeviceAuthorizationEndpointAuthenticationMethods.Add(OpenIddictConstants.ClientAuthenticationMethods.None);
            }
            return ValueTask.CompletedTask;
        }).SetOrder(int.MaxValue - 1));
    }

    /// <summary>Preserves the fixed S256/query/code profile and restricts explicit consent prompts to managed deployments.</summary>
    internal static void Configure(OpenIddictServerOptions options, ProtocolProfiles profiles)
    {
        options.RequestTokenLifetime = TimeSpan.FromSeconds(profiles.Pilot || profiles.Managed
            ? PilotProfile.InteractionSeconds : AdministratorRegistrationPolicy.ProofLifetimeSeconds);
        options.CodeChallengeMethods.Clear();
        options.CodeChallengeMethods.Add(OpenIddictConstants.CodeChallengeMethods.Sha256);
        options.PromptValues.Clear();
        options.PromptValues.Add(OpenIddictConstants.PromptValues.None);
        options.ResponseModes.Clear();
        options.ResponseModes.Add(OpenIddictConstants.ResponseModes.Query);
        options.ClientAuthenticationMethods.Clear();
        options.Scopes.Clear();
        options.Scopes.Add(OpenIddictConstants.Scopes.OpenId);
        if (profiles.Managed)
        {
            options.PromptValues.Add(OpenIddictConstants.PromptValues.Consent);
            options.ClientAuthenticationMethods.Add(OpenIddictConstants.ClientAuthenticationMethods.None);
        }
        if (profiles.Pilot || profiles.Managed)
        {
            options.PromptValues.Add(OpenIddictConstants.PromptValues.Login);
            options.ClientAuthenticationMethods.Add(OpenIddictConstants.ClientAuthenticationMethods.ClientSecretBasic);
            if (profiles.Pilot)
            {
                options.Scopes.Add(PilotProfile.Scope);
            }
        }
        if (profiles.Administrator is not null)
        {
            options.ClientAuthenticationMethods.Add(OpenIddictConstants.ClientAuthenticationMethods.PrivateKeyJwt);
            options.Scopes.Add(AdministratorProtocolIdentity.Scope);
        }
    }
}
