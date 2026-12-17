using System.Security.Claims;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace IdentityPlatform.AuthServer.Features.Protocol.Revocation;

/// <summary>Hold one authenticated request, current native token and sealed result under a single governance lock.</summary>
internal sealed class RevocationSession : IOpenIddictServerHandler<ProcessAuthenticationContext>,
    IOpenIddictServerHandler<ValidateRevocationRequestContext>, IOpenIddictServerHandler<HandleRevocationRequestContext>,
    IOpenIddictServerHandler<ApplyRevocationResponseContext>
{
    private ProtocolStorageTransaction? phase;
    private OpenIddictServerTransaction? transaction;
    private ManagedRegistration? caller;
    private ClaimsPrincipal? principal;
    private OfflineSession? family;
    private object? entry;
    private string? origin;
    private string? error;
    private bool applied;
    private bool handled;
    private static ProtocolStorageAmbient Ambient => ProtocolStorageAmbient.Current ?? throw ProtocolStorageOwner.Unavailable();

    /// <summary>Allow native assertion consumption in its independent child before opening the mutation transaction.</summary>
    internal static async Task<ProtocolResponseOutcome> RunAsync(HttpContext http, ProtocolStorageScope scope, RequestDelegate next,
        ProtocolHostRequest host, DevicePublication publication, CancellationToken token)
    {
        var session = scope.Services.GetRequiredService<RevocationSession>();
        try
        {
            await next(http);
            var outer = host.Outer ?? throw ProtocolStorageOwner.Unavailable();
            host.RequireInferred(outer);
            if (!ReferenceEquals(session.transaction, outer.Transaction) || !session.applied ||
                !(outer.IsRequestHandled || outer.IsRejected) || outer.IsRequestSkipped ||
                session.caller is not null && (session.handled == outer.IsRejected || outer.IsRejected && outer.Error != Errors.InvalidToken))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            await publication.FreezeAsync(http);
            session.VerifyEnvelope(http);
            if (session.phase is null)
            {
                return session.Denial(http, outer.Transaction);
            }
            await session.phase.CommitAsync(token);
            return ProtocolResponseOutcome.Committed;
        }
        finally
        {
            if (session.phase is not null)
            {
                await session.phase.DisposeAsync();
            }
        }
    }

    /// <summary>Only a recognized assertion phase may precede the sealed client denial. Require its exact settled outcome.</summary>
    private ProtocolResponseOutcome Denial(HttpContext http, OpenIddictServerTransaction source)
    {
        if (caller is not null || error is null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (source.GetProperty<ProtocolStoragePhase>(typeof(ManagedClientAssertion).FullName!) is not { } assertion)
        {
            return ProtocolResponseOutcome.ReadOnly;
        }
        if (error != Errors.InvalidClient)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var capture = http.Features.Get<IHttpResponseFeature>() as ProtocolResponseCapture ?? throw ProtocolStorageOwner.Unavailable();
        var request = Ambient.Request;
        request.AdmitError(ProtocolResponseOutput.FromSealedDenial(http, Ambient, capture), request.CaptureErrorCheckpoint([assertion]));
        return ProtocolResponseOutcome.VerifiedNativeError;
    }

    /// <summary>Require live credentials after native authentication and before even an unknown token is inspected.</summary>
    public async ValueTask HandleAsync(ProcessAuthenticationContext context)
    {
        if (context.EndpointType != OpenIddictServerEndpointType.Revocation)
        {
            return;
        }
        if (transaction is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        transaction = context.Transaction;
        var scope = Ambient.Scope;
        var token = context.CancellationToken;
        phase = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        await ManagedRegistration.LockAsync(scope, token);
        caller = await RevocationClient.ReadAsync(scope, transaction, token);
        if (caller is null)
        {
            context.Reject(Errors.InvalidClient);
            return;
        }
        if (caller.CredentialExpiresAt is { } deadline)
        {
            Ambient.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(deadline));
        }
        var http = transaction.GetHttpRequest()!.HttpContext;
        if (http.Request.Headers.Origin.Count != 0)
        {
            origin = http.Request.Headers.Origin.ToString();
            ManagedBrowserCors.Publish(http, caller);
        }
    }

    /// <summary>Replace redemption-specific status processing with a read-only check on the exact native row.</summary>
    internal static async ValueTask ValidateEntryAsync(ValidateTokenContext context)
    {
        var session = Ambient.Scope.Services.GetRequiredService<RevocationSession>();
        if (!ReferenceEquals(session.transaction, context.Transaction) || session.caller is null || session.principal is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (context.Principal is not { } candidate || !await session.BindAsync(candidate, session.caller, context.CancellationToken))
        {
            context.Reject(Errors.InvalidToken);
            return;
        }
        session.principal = candidate;
    }

    /// <summary>Require a single presenter and stored application, subject, authorization, expiry and current token status.</summary>
    private async ValueTask<bool> BindAsync(ClaimsPrincipal candidate, ManagedRegistration registration, CancellationToken token)
    {
        var scope = Ambient.Scope;
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var refresh = candidate.HasTokenType(TokenTypeIdentifiers.RefreshToken);
        var type = refresh ? TokenTypeIdentifiers.RefreshToken : TokenTypeIdentifiers.AccessToken;
        if (candidate.GetPresenters() is not [var presenter] || presenter != registration.ClientId ||
            !refresh && candidate.GetClaim(Claims.ClientId) != presenter ||
            await AdministratorNativeToken.ExpirationAsync(scope, candidate, type, registration.ApplicationId, token) is not { } expiration ||
            await manager.FindByIdAsync(candidate.GetTokenId()!, token) is not { } current ||
            !await manager.HasStatusAsync(current, Statuses.Valid, token))
        {
            return false;
        }
        if (refresh)
        {
            if (!registration.Offline || candidate.GetAuthorizationId() is not { } authorization ||
                await OfflineRedemption.FamilyAsync(scope, candidate, registration, authorization, expiration, token) is not { } offline ||
                offline.TokenId != candidate.GetTokenId())
            {
                return false;
            }
            family = offline;
        }
        entry = current;
        return true;
    }

    /// <summary>Permit only the validated managed token-issuing profile to surrender its own credential.</summary>
    public ValueTask HandleAsync(ValidateRevocationRequestContext context)
    {
        if (!ReferenceEquals(transaction, context.Transaction) || caller is null || caller.ClientId != context.ClientId ||
            principal is null || !ReferenceEquals(principal, context.GenericTokenPrincipal))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return ValueTask.CompletedTask;
    }

    /// <summary>Apply the verified transition once. A failed manager write must escape token error normalization.</summary>
    public async ValueTask HandleAsync(HandleRevocationRequestContext context)
    {
        if (handled || !ReferenceEquals(transaction, context.Transaction) || caller is null || entry is null ||
            !ReferenceEquals(principal, context.GenericTokenPrincipal) ||
            !caller.Matches(await RevocationClient.ReadAsync(Ambient.Scope, context.Transaction, context.CancellationToken)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (family is not null)
        {
            await OfflineRevocation.EndAsync(Ambient.Scope, family, OfflineRevocation.ClientRevocation, context.CancellationToken);
        }
        else
        {
            await AccessRevocation.EndAsync(Ambient.Scope, entry, caller.ApplicationId, context.CancellationToken);
        }
        handled = true;
    }

    /// <summary>Only an authenticated caller receives the same empty result for success and invalid token.</summary>
    public ValueTask HandleAsync(ApplyRevocationResponseContext context)
    {
        if (applied || transaction is not null && !ReferenceEquals(context.Transaction, transaction))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        applied = true;
        transaction = context.Transaction;
        var response = context.Response;
        if (caller is null)
        {
            error = response.Error == Errors.InvalidRequest ? Errors.InvalidRequest : Errors.InvalidClient;
        }
        else if (response.Error is not (null or Errors.InvalidToken) || handled && response.Error is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        foreach (var name in response.GetParameters().Keys.ToArray())
        {
            response.RemoveParameter(name);
        }
        if (error is not null)
        {
            response.Error = error;
        }
        return ValueTask.CompletedTask;
    }

    /// <summary>Validate the actual native response, including the empty success object, before committing any changes.</summary>
    private void VerifyEnvelope(HttpContext http)
    {
        if (origin is not null)
        {
            ManagedBrowserCors.RequireHeaders(http, origin);
        }
        var capture = http.Features.Get<IHttpResponseFeature>() as ProtocolResponseCapture ?? throw ProtocolStorageOwner.Unavailable();
        var expected = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (error is not null)
        {
            expected.Add(Parameters.Error, JsonSerializer.SerializeToElement(error));
        }
        DeviceResponse.RequireBody(capture, error, expected, expected.ContainsKey, allowEmpty: error is null);
    }
}
