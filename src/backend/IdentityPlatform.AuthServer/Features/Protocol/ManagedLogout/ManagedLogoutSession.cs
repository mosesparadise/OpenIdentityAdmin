using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedLogout;

/// <summary>Own the managed branch of a genuine native end-session validation through one settled phase and parent publication.</summary>
internal sealed class ManagedLogoutSession(HttpContext http, ManagedLogoutInput input, OpenIddictServerEvents.ValidateEndSessionRequestContext validation)
{
    private readonly System.Security.Claims.ClaimsPrincipal? original = validation.IdentityTokenHintPrincipal;
    private readonly string? claims = Fingerprint(validation);
    private ProtocolStoragePhase? phase;
    private int pageStatus = StatusCodes.Status400BadRequest;
    internal bool Ended
    {
        get; private set;
    }

    /// <summary>Require the original browser proof and native hint through confirmation, sign-out and cleanup.</summary>
    internal void RequireCurrent()
    {
        if (!ReferenceEquals(input, http.Items[typeof(ManagedLogoutInput)]) || !input.Matches(http, validation.Request) ||
            !ReferenceEquals(original, validation.IdentityTokenHintPrincipal) ||
            claims != Fingerprint(validation) || validation.Request.PostLogoutRedirectUri != validation.PostLogoutRedirectUri)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Freeze the exact native identity including claim multiplicity across nested protocol callbacks.</summary>
    private static string? Fingerprint(OpenIddictServerEvents.ValidateEndSessionRequestContext context) =>
        context.IdentityTokenHintPrincipal is { } hint ? FactorBinding.Digest(hint.Claims.Select(value =>
            new
            {
                hint.Identity!.AuthenticationType,
                value.Type,
                value.Value,
                value.ValueType,
                value.Issuer
            }).ToArray()) : null;

    /// <summary>Read under governance on both legs. Stage native formatting while the owning phase is live and commit before releasing any output.</summary>
    internal async Task RunAsync(ProtocolStorageScope scope, ProtocolStorageRequest request, Func<Task> format, CancellationToken token)
    {
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        phase = scope.Owner.Capture(write: true);
        var session = await ManagedLogoutAuthority.ReadAsync(scope, validation.IdentityTokenHintPrincipal,
            validation.Request, input.BrowserDigest, token);
        if (session is null)
        {
            await IssuerLogoutPage.ManagedFailureAsync(http);
        }
        else
        {
            request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(session.Deadline));
            await DecideAsync(scope, session, token);
        }
        RequireCurrent();
        if (Ended)
        {
            await format();
            await session!.VerifyAsync(scope, token);
            RequireCurrent();
            await transaction.CommitAsync(token);
        }
    }

    /// <summary>Only a protected same-origin decision bound to the exact reviewed row can end its session.</summary>
    private async Task DecideAsync(ProtocolStorageScope scope, ManagedLogoutAuthority session, CancellationToken token)
    {
        var antiforgery = scope.Services.GetRequiredService<IAntiforgery>();
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        if (!input.Confirming)
        {
            var envelope = input.Seal(http, session.Binding, session.BrowserDigest, now, session.Deadline);
            if (envelope.Length > ManagedLogoutInput.MaximumEnvelope)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            pageStatus = StatusCodes.Status200OK;
            await IssuerLogoutPage.ManagedAsync(http, validation.Request, envelope,
                antiforgery.GetAndStoreTokens(http).RequestToken ?? throw ProtocolStorageOwner.Unavailable());
            return;
        }
        if (!input.Reviewed(session.Binding, now, session.Deadline) || !await antiforgery.IsRequestValidAsync(http))
        {
            await IssuerLogoutPage.ManagedFailureAsync(http);
            return;
        }
        RequireCurrent();
        if (input.Cancelled)
        {
            pageStatus = StatusCodes.Status200OK;
            await IssuerLogoutPage.CancelledAsync(http);
            return;
        }
        await session.EndAsync(scope, token);
        Ended = true;
    }

    /// <summary>Prevent a callback from turning an inert review or local denial into a redirect or different response.</summary>
    internal ManagedResponseFreeze FreezePage()
    {
        if (http.Features.Get<IHttpResponseFeature>() is not ProtocolResponseCapture capture || capture.StatusCode != pageStatus ||
            capture.Headers.Location.Count != 0 || capture.Bytes.IsEmpty)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return new ManagedResponseFreeze(capture);
    }

    /// <summary>Require a rollback for local pages and exactly one committed phase for sign-out after actual transaction and scope cleanup.</summary>
    internal ProtocolStorageCheckpoint Checkpoint(ProtocolStorageRequest request) =>
        request.CaptureSingleCheckpoint(phase ?? throw ProtocolStorageOwner.Unavailable(), logoutPage: !Ended);
}
