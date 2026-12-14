using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Client;
using OpenIddict.Client.SystemNetHttp;
using static OpenIddict.Client.OpenIddictClientEvents;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Explicit native client scheme with durable one-use reference state and no forwarding or default sign-in scheme.</summary>
internal static class Setup
{
    private const string Encryption = "federation/encryption/v1";
    private const string Signing = "federation/signing/v1";
    private const string Correlation = "__Host-external-correlation";
    private const string Root = "/";
    private const int TimeoutSeconds = 5;
    private const int Offset = 500;

    /// <summary>Installs a single client only for the configured ordinary account host.</summary>
    internal static void AddFederation(this IServiceCollection services, FederationProfile profile)
    {
        services.AddSingleton(profile);
        services.AddScoped<FederationAccounts>();
        services.AddSingleton<ReviewProtection>();
        services.AddOpenIddict().AddClient(client =>
        {
            client.AllowAuthorizationCodeFlow().SetRedirectionEndpointUris(FederationProfile.Callback)
                .AddEncryptionKey(profile.Derive(Encryption)).AddSigningKey(profile.Derive(Signing))
                .AddRegistration(profile.CreateRegistration());
            client.Configure(options =>
            {
                options.ClientUri = profile.Local;
                options.StateTokenLifetime = FederationProfile.Lifetime;
            });
            ConfigureProof(client, profile);
            ConfigureTransport(client);
            client.UseAspNetCore().DisableAutomaticAuthenticationSchemeForwarding().EnableRedirectionEndpointPassthrough()
                .EnableErrorPassthrough().Configure(options =>
                {
                    options.CookieBuilder.Name = Correlation;
                    options.CookieBuilder.Path = Root;
                    options.CookieBuilder.SecurePolicy = CookieSecurePolicy.Always;
                    options.CookieBuilder.SameSite = SameSiteMode.Lax;
                    options.CookieBuilder.HttpOnly = true;
                });
        });
    }

    /// <summary>Pins the exact issuer and signature after native compatibility defaults. Never fetch additional claims.</summary>
    private static void ConfigureProof(OpenIddictClientBuilder client, FederationProfile profile)
    {
        client.AddEventHandler<PrepareAuthorizationRequestContext>(handler => handler
            .UseInlineHandler(context => { context.Request.Prompt = OpenIddictConstants.PromptValues.Login; return default; }));
        client.AddEventHandler<ValidateTokenContext>(handler => handler.UseInlineHandler(context =>
        {
            if (context.ValidTokenTypes.SetEquals([OpenIddictConstants.TokenTypeIdentifiers.IdentityToken]))
            {
                context.TokenValidationParameters.ValidIssuers = [profile.Issuer.AbsoluteUri];
                context.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
                context.TokenValidationParameters.ClockSkew = TimeSpan.Zero;
            }
            return default;
        }).SetOrder(OpenIddictClientHandlers.Protection.ResolveTokenValidationParameters.Descriptor.Order + Offset));
        client.AddEventHandler<ProcessAuthenticationContext>(handler => handler.UseInlineHandler(FederationIdentity.CaptureAsync)
            .SetOrder(int.MaxValue - Offset));
        client.AddEventHandler<ProcessAuthenticationContext>(handler => handler
            .UseInlineHandler(context => { context.DisableUserInfoRetrieval = true; return default; })
            .SetOrder(OpenIddictClientHandlers.EvaluateUserInfoRequest.Descriptor.Order - Offset));
    }

    /// <summary>Bounds the only outbound request and forbids retries, cookies, proxies, redirection and response expansion.</summary>
    private static void ConfigureTransport(OpenIddictClientBuilder client)
    {
        const int MaximumBytes = 65536;
        client.UseSystemNetHttp(http =>
        {
            http.Configure(options => { options.HttpErrorPolicy = null; options.HttpResiliencePipeline = null; });
            http.ConfigureHttpClient(value => { value.Timeout = TimeSpan.FromSeconds(TimeoutSeconds); value.MaxResponseContentBufferSize = MaximumBytes; });
            http.ConfigureHttpClientHandler(value =>
            {
                value.AllowAutoRedirect = false;
                value.UseProxy = false;
                value.UseCookies = false;
                value.AutomaticDecompression = System.Net.DecompressionMethods.None;
            });
        });
        client.AddEventHandler<ExtractTokenResponseContext>(handler => handler.UseInlineHandler(context =>
        {
            var response = context.Transaction.GetHttpResponseMessage();
            if (response is null || response.Content.Headers.ContentEncoding.Count != 0 || !response.IsSuccessStatusCode)
            {
                response?.Dispose();
                context.Reject(OpenIddictConstants.Errors.ServerError);
            }
            return default;
        }).SetOrder(OpenIddictClientSystemNetHttpHandlers.DecompressResponseContent<ExtractTokenResponseContext>.Descriptor.Order - Offset));
    }
}
