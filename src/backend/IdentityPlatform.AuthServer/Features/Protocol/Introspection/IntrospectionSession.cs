using System.Security.Claims;
using System.Text.Json;
using IdentityPlatform.AuthServer.Features.Protocol.Devices;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;
using static OpenIddict.Server.OpenIddictServerEvents;

namespace IdentityPlatform.AuthServer.Features.Protocol.Introspection;

/// <summary>Keep one native authentication, principal and bounded response within the original issuer storage transaction.</summary>
internal sealed class IntrospectionSession : IOpenIddictServerHandler<ProcessAuthenticationContext>,
    IOpenIddictServerHandler<HandleIntrospectionRequestContext>, IOpenIddictServerHandler<ApplyIntrospectionResponseContext>
{
    private const string Active = "active";
    private OpenIddictServerTransaction? transaction;
    private IntrospectionClient? caller;
    private ClaimsPrincipal? principal;
    private AccessProjection? projection;
    private Dictionary<string, JsonElement>? expected;
    private string? error;
    private static ProtocolStorageAmbient Ambient => ProtocolStorageAmbient.Current ?? throw ProtocolStorageOwner.Unavailable();

    /// <summary>Run the full OpenIddict middleware. Commit only after the native formatter, fresh authority and exact bytes agree.</summary>
    internal static async Task<ProtocolResponseOutcome> RunAsync(HttpContext http, ProtocolStorageScope scope, RequestDelegate next,
        ProtocolHostRequest host, DevicePublication publication, CancellationToken token)
    {
        await using var phase = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        await next(http);
        var outer = host.Outer ?? throw ProtocolStorageOwner.Unavailable();
        host.RequireInferred(outer);
        var session = scope.Services.GetRequiredService<IntrospectionSession>();
        if (!ReferenceEquals(session.transaction, outer.Transaction) || session.expected is null ||
            !(outer.IsRequestHandled || outer.IsRejected) || outer.IsRequestSkipped)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await publication.FreezeAsync(http);
        var capture = http.Features.Get<IHttpResponseFeature>() as ProtocolResponseCapture ?? throw ProtocolStorageOwner.Unavailable();
        DeviceResponse.RequireBody(capture, session.error, session.expected, session.expected.ContainsKey);
        if (session.caller is { } client && (client != await IntrospectionClient.ReadAsync(scope, client.Resource, token) ||
            session.projection is not null && !await session.projection.VerifyAsync(scope, client, session.principal!, token)))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await phase.CommitAsync(token);
        return ProtocolResponseOutcome.Committed;
    }

    /// <summary>After native Basic authentication, repeat credential verification under governance before processing even a malformed token.</summary>
    public async ValueTask HandleAsync(ProcessAuthenticationContext context)
    {
        if (context.EndpointType != OpenIddictServerEndpointType.Introspection)
        {
            return;
        }
        var scope = Ambient.Scope;
        var token = context.CancellationToken;
        await ManagedRegistration.LockAsync(scope, token);
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        if (caller is not null || context.Request?.ClientId is not { } client || context.Request.ClientSecret is not { Length: > 0 } secret ||
            await IntrospectionClient.ReadAsync(scope, client, token) is not { } current || current.ExpiresAt <= scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds() ||
            await manager.FindByIdAsync(current.ApplicationId, token) is not { } app || !await manager.ValidateClientSecretAsync(app, secret, token))
        {
            context.Reject(Errors.InvalidClient);
            return;
        }
        transaction = context.Transaction;
        caller = current;
        Ambient.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(current.ExpiresAt));
    }

    /// <summary>Only the validated native principal may contribute to a positive result.</summary>
    public async ValueTask HandleAsync(HandleIntrospectionRequestContext context)
    {
        if (!ReferenceEquals(transaction, context.Transaction) || caller is null || principal is not null ||
            context.GenericTokenPrincipal is not { } validated)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        principal = validated;
        projection = await AccessProjection.ReadAsync(Ambient.Scope, caller, validated, context.CancellationToken);
        if (projection is not null)
        {
            Ambient.Request.RestrictPublication(projection.Expiration);
        }
    }

    /// <summary>Strip all default claims and error details. Only an authenticated resource can distinguish active from inactive.</summary>
    public ValueTask HandleAsync(ApplyIntrospectionResponseContext context)
    {
        if (expected is not null || transaction is not null && !ReferenceEquals(transaction, context.Transaction))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        transaction = context.Transaction;
        var response = context.Response;
        var active = (bool?)response.GetParameter(Active) == true && response.Error is null;
        error = caller is null ? response.Error == Errors.InvalidRequest ? Errors.InvalidRequest : Errors.InvalidClient : null;
        foreach (var name in response.GetParameters().Keys.ToArray())
        {
            response.RemoveParameter(name);
        }
        if (error is not null)
        {
            response.Error = error;
        }
        else if (active && projection is { } result)
        {
            response.SetParameter(Active, true);
            response.SetParameter(Claims.Subject, result.Subject);
            response.SetParameter(Parameters.ClientId, result.Presenter);
            response.SetParameter(Claims.Audience, result.Resource);
            response.SetParameter(Parameters.Scope, result.Scope);
            response.SetParameter(Claims.ExpiresAt, result.Expiration.ToUnixTimeSeconds());
        }
        else
        {
            response.SetParameter(Active, false);
        }
        expected = response.GetParameters().ToDictionary(pair => pair.Key, pair => (JsonElement)pair.Value, StringComparer.Ordinal);
        return ValueTask.CompletedTask;
    }
}
