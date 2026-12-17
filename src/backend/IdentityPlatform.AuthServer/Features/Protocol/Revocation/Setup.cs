using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreHandlers;
using static OpenIddict.Server.OpenIddictServerEvents;
using Native = OpenIddict.Server.OpenIddictServerHandlers.Revocation;

namespace IdentityPlatform.AuthServer.Features.Protocol.Revocation;

/// <summary>Bind managed revocation to the native endpoint and its credential, permission and mutation slots.</summary>
internal static class Setup
{
    private const string SigningAlgorithms = "revocation_endpoint_auth_signing_alg_values_supported";

    /// <summary>Keep native extraction, authentication, validation and formatting. Apply the managed owner policy only here.</summary>
    internal static OpenIddictServerBuilder AddManagedRevocation(this OpenIddictServerBuilder builder)
    {
        builder.SetRevocationEndpointUris(RevocationTransport.Path);
        builder.Services.AddScoped<RevocationSession>();
        builder.AddEventHandler<HandleConfigurationRequestContext>(handler => handler.UseInlineHandler(context =>
        {
            var methods = context.RevocationEndpointAuthenticationMethods;
            methods.Clear();
            context.Metadata[SigningAlgorithms] = System.Text.Json.JsonSerializer.SerializeToElement(new[] { Microsoft.IdentityModel.Tokens.SecurityAlgorithms.RsaSha256 });
            methods.UnionWith([OpenIddictConstants.ClientAuthenticationMethods.None, OpenIddictConstants.ClientAuthenticationMethods.ClientSecretBasic,
                OpenIddictConstants.ClientAuthenticationMethods.PrivateKeyJwt]);
            return ValueTask.CompletedTask;
        }).SetOrder(int.MaxValue - 1));
        builder.AddEventHandler<ProcessAuthenticationContext>(handler => handler.UseScopedHandler<RevocationSession>()
            .SetOrder(OpenIddictServerHandlers.ValidateGenericToken.Descriptor.Order - 1));
        builder.AddEventHandler<ValidateTokenContext>(handler => handler.UseInlineHandler(context =>
        {
            if (context.EndpointType == OpenIddictServerEndpointType.Revocation &&
                !context.ValidTokenTypes.Contains(OpenIddictConstants.TokenTypeIdentifiers.Private.ClientAssertion))
            {
                context.ValidTokenTypes.IntersectWith([OpenIddictConstants.TokenTypeIdentifiers.AccessToken, OpenIddictConstants.TokenTypeIdentifiers.RefreshToken]);
            }
            return ValueTask.CompletedTask;
        }).SetOrder(int.MinValue + 1));
        builder.RemoveEventHandler(Native.ValidateEndpointPermissions.Descriptor);
        builder.AddEventHandler<ValidateRevocationRequestContext>(handler => handler.UseScopedHandler<RevocationSession>()
            .SetOrder(Native.ValidateEndpointPermissions.Descriptor.Order));
        builder.RemoveEventHandler(Native.RevokeToken.Descriptor);
        builder.AddEventHandler<HandleRevocationRequestContext>(handler => handler.UseScopedHandler<RevocationSession>()
            .SetOrder(Native.RevokeToken.Descriptor.Order));
        builder.AddEventHandler<ApplyRevocationResponseContext>(handler => handler.UseScopedHandler<RevocationSession>()
            .SetOrder(AttachHttpResponseCode<ApplyRevocationResponseContext>.Descriptor.Order - 1));
        return builder;
    }
}
