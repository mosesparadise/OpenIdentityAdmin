using System.Security.Claims;
using IdentityPlatform.AuthServer.Features.Accounts.Login;
using IdentityPlatform.AuthServer.Features.Pilot;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;

namespace IdentityPlatform.AuthServer.Features.Protocol.Authorize;

/// <summary>Implements the pilot authorization decision for a validated native request.</summary>
/// <example><code>app.MapGet("/connect/authorize", AuthorizeEndpoint.HandleAsync);</code></example>
public static class AuthorizeEndpoint
{
    private const string ValidatedRequest = "Validated request required.", Login = "/account/login?interaction=";

    /// <summary>Checks registration, proof key and request-token binding before evaluating a pilot session.</summary>
    /// <example><code>var decision = await AuthorizeEndpoint.HandleAsync(http, interactions, eligibility, clock);</code></example>
    public static async Task<IResult> HandleAsync(HttpContext context, LoginInteractions interactions,
        PilotEligibility eligibility, TimeProvider time)
    {
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException(ValidatedRequest);
        if (request.HasPromptValue(OpenIddictConstants.PromptValues.Consent) || !ProofKeyPolicy.IsChallenge(request.CodeChallenge) ||
            !AuthenticationFreshness.TryGetMaximumAge(request, out var maximumAge))
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.InvalidRequest);
        }
        if (!await eligibility.RegistrationAsync(request.ClientId, request.GetScopes(), context.RequestAborted))
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.AccessDenied);
        }
        var native = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        var token = native.Properties?.GetParameter<ClaimsPrincipal>(OpenIddictServerAspNetCoreConstants.Properties.RequestTokenPrincipal);
        var tokenId = token?.GetTokenId();
        if (tokenId is null || request.RequestUri is null || token?.GetExpirationDate() is not { } expiry)
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.InvalidRequest);
        }
        var cookie = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var session = await eligibility.SessionAsync(cookie.Principal?.FindFirstValue(PilotProfile.SessionClaim),
            cookie.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), context.RequestAborted);
        return await DecideAsync(context, interactions, request, time, session, tokenId, expiry.ToUnixTimeSeconds(), maximumAge);
    }

    /// <summary>Resolves fresh login, continuation, or the final gated native code response.</summary>
    private static async Task<IResult> DecideAsync(HttpContext context, LoginInteractions interactions, OpenIddictRequest request,
        TimeProvider time, LocalIdentitySession? session, string tokenId, long expires, long? maximumAge)
    {
        var interaction = await interactions.FindAsync(tokenId, context.RequestAborted);
        var freshRequired = session is null || AuthenticationFreshness.Required(request, maximumAge, session.AuthenticatedAt,
            time.GetUtcNow().ToUnixTimeSeconds());
        if (interaction is null)
        {
            if (request.HasPromptValue(OpenIddictConstants.PromptValues.None) && freshRequired)
            {
                return ProtocolError.Create(OpenIddictConstants.Errors.LoginRequired);
            }
            interaction = await interactions.CreateAsync(context, tokenId, request.RequestUri!, expires);
            return interaction is null ? ProtocolError.Create(OpenIddictConstants.Errors.TemporarilyUnavailable) :
                Results.LocalRedirect(freshRequired ? Login + interaction.Id : LoginInteractions.Resume(interaction));
        }
        interaction = await interactions.BoundAsync(context, interaction.Id);
        if (interaction is null)
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.AccessDenied);
        }
        var completed = interaction.CompletedSessionId is not null;
        if (completed && (session is null || interaction.CompletedSessionId != session.Id || interaction.CompletedUserId != session.UserId))
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.AccessDenied);
        }
        if (completed && maximumAge is > 0 && session is not null &&
            time.GetUtcNow().ToUnixTimeSeconds() - session.AuthenticatedAt > maximumAge)
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.LoginRequired);
        }
        if (session is null || freshRequired && !completed)
        {
            return request.HasPromptValue(OpenIddictConstants.PromptValues.None)
                ? ProtocolError.Create(OpenIddictConstants.Errors.LoginRequired)
                : Results.LocalRedirect(Login + interaction.Id);
        }
        if (!await interactions.ConsumeAsync(interaction, session, context.RequestAborted))
        {
            return ProtocolError.Create(OpenIddictConstants.Errors.AccessDenied);
        }
        context.Response.Cookies.Delete(PilotProfile.CorrelationPrefix + interaction.Id, LoginInteractions.CookieOptions());
        return new PilotCodeResult(session);
    }
}
