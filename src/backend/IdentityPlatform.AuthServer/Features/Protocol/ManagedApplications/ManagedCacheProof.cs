using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Owns exactly one anonymous cached-request generation and its actual native self-redirect under one write epoch.</summary>
internal sealed class ManagedCacheProof
{
    private readonly ProtocolStorageScope scope;
    private readonly ProtocolStoragePhase phase;
    private readonly ProtocolStorageRequest request;
    private readonly OpenIddictServerEvents.ProcessSignInContext signIn;
    private readonly ManagedCacheResponse response;
    private readonly NativeResponseCompletion? pushed;
    private NativeIssuedToken? entry;
    private bool generating;

    /// <summary>Creates a separate managed observation capability, never an administrator issuance permit.</summary>
    internal ManagedCacheProof(ProtocolStorageScope scope, OpenIddictServerEvents.ProcessSignInContext signIn)
    {
        this.scope = scope;
        this.signIn = signIn;
        phase = scope.Owner.Capture(write: true);
        request = ProtocolStorageAmbient.Current!.Request;
        response = new(signIn);
        if (signIn.EndpointType == OpenIddictServerEndpointType.PushedAuthorization)
        {
            pushed = new(signIn, string.Empty, AllowsPush);
        }
        if (Find(signIn.Transaction) is not null || NativeIssuanceProof.Find(signIn.Transaction) is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        signIn.Transaction.SetProperty(typeof(ManagedCacheProof).FullName!, this);
    }

    /// <summary>Resolves only the privately attached cache observation in this native transaction.</summary>
    internal static ManagedCacheProof? Find(OpenIddictServerTransaction transaction) =>
        transaction.GetProperty<ManagedCacheProof>(typeof(ManagedCacheProof).FullName!);

    /// <summary>Observes precisely one genuine native reference-request generation; nested or additional artifacts fail closed.</summary>
    internal async ValueTask GenerateAsync(OpenIddictServerEvents.GenerateTokenContext context, Func<ValueTask> native)
    {
        RequireCurrent();
        if (entry is not null || generating || !ReferenceEquals(context.Transaction, signIn.Transaction) ||
            context.TokenType != OpenIddictConstants.TokenTypeIdentifiers.Private.RequestToken || context.ClientId != signIn.ClientId)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        entry = new(context, signIn.ClientId!);
        generating = true;
        try
        {
            await native();
            RequireCurrent();
            if (!context.IsRejected)
            {
                entry.Complete();
            }
        }
        catch { request.Fail(); scope.Owner.Fail(); throw; }
        finally { generating = false; }
    }

    /// <summary>Delegates actual native preparation/create/sign/persist stages through the existing low-level observation mechanism.</summary>
    internal async ValueTask ObserveAsync(OpenIddictServerEvents.GenerateTokenContext context, Func<NativeIssuedToken, ValueTask> operation)
    {
        try
        {
            RequireCurrent();
            if (!generating || entry is null)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            entry.RequireContext(context);
            await operation(entry);
            RequireCurrent();
        }
        catch { request.Fail(); scope.Owner.Fail(); throw; }
    }

    /// <summary>Observes the actual installed self-redirect formatter, distinct from authorization-code query responses.</summary>
    internal async ValueTask FormatAsync(OpenIddictServerEvents.BaseRequestContext context, Func<ValueTask> native)
    {
        try
        {
            RequireCurrent();
            if (pushed is not null)
            {
                await pushed.ObserveAsync(context, native);
            }
            else if (context is OpenIddictServerEvents.ApplyAuthorizationResponseContext redirect)
            {
                await response.ObserveAsync(redirect, native);
            }
            else
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            RequireCurrent();
        }
        catch { request.Fail(); scope.Owner.Fail(); throw; }
    }

    /// <summary>Requires native persistence, reference resolution and frozen formatter output after all response callbacks have completed.</summary>
    internal async ValueTask<bool> VerifyAsync(string application, CancellationToken token)
    {
        RequireCurrent();
        return !generating && entry is not null && Current() && entry.Matches(signIn.RequestTokenPrincipal, signIn.RequestToken) &&
            await entry.VerifyAsync(scope, scope.Services.GetRequiredService<IOpenIddictTokenManager>(), application, token) && Current();
    }

    /// <summary>Bind a native JSON reference and finite numeric lifetime to the only generated anonymous credential.</summary>
    private static bool AllowsPush(OpenIddictServerEvents.ProcessSignInContext context) =>
        NativeParResponse.Allows(context.Response, ManagedLoginRules.LifetimeSeconds) &&
        !string.IsNullOrEmpty(context.RequestToken) &&
        context.Response.RequestUri == OpenIddictConstants.RequestUris.Prefixes.Generic + context.RequestToken;

    /// <summary>Backchannel success can publish neither browser cookies nor a redirect.</summary>
    private bool Current()
    {
        if (pushed is null)
        {
            return response.Current();
        }
        var http = signIn.Transaction.GetHttpRequest()!.HttpContext;
        return pushed.IsCurrent() && AllowsPush(signIn) && http.Response.StatusCode == StatusCodes.Status201Created &&
            http.Response.Headers.SetCookie.Count == 0 && http.Response.Headers.Location.Count == 0;
    }

    /// <summary>Rejects a disposed, foreign or mutated native/HTTP epoch even when an exception was caught by another handler.</summary>
    private void RequireCurrent()
    {
        request.RequireCurrent();
        scope.Owner.Check(phase, signIn.CancellationToken);
        if (!ReferenceEquals(ProtocolStorageAmbient.Current?.Request, request) || !ReferenceEquals(ProtocolStorageAmbient.Current?.Scope, scope))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
