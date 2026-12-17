using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreHandlers;
using static OpenIddict.Server.OpenIddictServerEvents;
using static OpenIddict.Server.OpenIddictServerHandlers;

namespace IdentityPlatform.AuthServer.Features.Protocol.Introspection;

/// <summary>Enable only native, authenticated introspection on managed issuers.</summary>
internal static class Setup
{
    /// <summary>Authenticate before generic token validation and narrow the final native response before HTTP formatting.</summary>
    internal static OpenIddictServerBuilder AddManagedIntrospection(this OpenIddictServerBuilder builder)
    {
        builder.SetIntrospectionEndpointUris(IntrospectionTransport.Path);
        builder.Services.AddScoped<IntrospectionSession>();
        builder.AddEventHandler<HandleConfigurationRequestContext>(handler => handler.UseInlineHandler(context =>
        {
            context.IntrospectionEndpointAuthenticationMethods.Clear();
            context.IntrospectionEndpointAuthenticationMethods.Add(OpenIddictConstants.ClientAuthenticationMethods.ClientSecretBasic);
            return ValueTask.CompletedTask;
        }).SetOrder(int.MaxValue - 1));
        builder.AddEventHandler<ProcessAuthenticationContext>(handler => handler.UseScopedHandler<IntrospectionSession>()
            .SetOrder(ValidateGenericToken.Descriptor.Order - 1));
        builder.AddEventHandler<ValidateTokenContext>(handler => handler.UseInlineHandler(context =>
        {
            if (context.EndpointType == OpenIddictServerEndpointType.Introspection)
            {
                context.ValidTokenTypes.Clear();
                context.ValidTokenTypes.Add(OpenIddictConstants.TokenTypeIdentifiers.AccessToken);
            }
            return ValueTask.CompletedTask;
        }).SetOrder(int.MinValue + 1));
        builder.AddEventHandler<HandleIntrospectionRequestContext>(handler => handler.UseScopedHandler<IntrospectionSession>()
            .SetOrder(int.MaxValue - 1));
        builder.AddEventHandler<ApplyIntrospectionResponseContext>(handler => handler.UseScopedHandler<IntrospectionSession>()
            .SetOrder(AttachHttpResponseCode<ApplyIntrospectionResponseContext>.Descriptor.Order - 1));
        return builder;
    }
}
