using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.AuthServer.Features.Protocol.PilotReplay;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolTransport;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Hosting;

/// <summary>Retains the legacy pilot transport while owning all enabled administrator/discovery native requests before authentication.</summary>
internal static class ProtocolHosting
{
    private static readonly object MachinePublication = new();

    /// <summary>Consume the private receipt produced after the verified machine response and both watchdogs completed.</summary>
    internal static bool TakeMachinePublication(HttpContext http) =>
        http.Items.Remove(MachinePublication, out var owner) && ReferenceEquals(owner, http);

    /// <summary>Classifies with actual native URI semantics after shared account limits and before authentication resolves handlers.</summary>
    internal static async Task InvokeAsync(HttpContext http, RequestDelegate next)
    {
        var endpoint = await ProtocolEndpoint.ResolveAsync(http);
        var profiles = http.RequestServices.GetRequiredService<ProtocolProfiles>();
        var request = http.RequestServices.GetRequiredService<ProtocolHostRequest>();
        if (endpoint == OpenIddictServerEndpointType.Unknown && profiles.Managed && http.GetEndpoint()?.Metadata.GetMetadata<
            IdentityPlatform.AuthServer.Features.Accounts.ManagedApplications.ManagedAccountEndpoint>() is not null)
        {
            await IdentityPlatform.AuthServer.Features.Accounts.ManagedApplications.ManagedAccountBoundary.RunAsync(http, next);
        }
        else if (endpoint == OpenIddictServerEndpointType.Unknown)
        {
            if (!Accounts.Federation.FederationBoundary.Admit(http))
            {
                return;
            }
            var account = profiles.Pilot && http.GetEndpoint()?.Metadata.GetMetadata<PilotAccountEndpoint>() is not null;
            request.Bind(http, endpoint, account ? ProtocolHostMode.PilotAccount : ProtocolHostMode.Unknown);
            if (account)
            {
                http.RequestServices.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.LegacyPilot);
            }
            await next(http);
        }
        else
        {
            await RunConfiguredAsync(http, next, endpoint, profiles, request);
        }
    }

    /// <summary>Starts the original hard watchdog before asynchronous form classification and retains it through actual completion.</summary>
    private static async Task RunConfiguredAsync(HttpContext http, RequestDelegate next, OpenIddictServerEndpointType endpoint,
        ProtocolProfiles profiles, ProtocolHostRequest host)
    {
        var deviceOutput = new Devices.DevicePublication();
        var request = new ProtocolStorageRequest(http.RequestServices.GetRequiredService<TimeProvider>(), http.RequestAborted, deviceOutput.Require);
        var deadline = new ProtocolResponseDeadline(http, request);
        bool publishedMachine;
        await using (deadline)
        {
            if (profiles.Pilot && await PilotTransportIdentity.MatchesAsync(http, endpoint))
            {
                request.RequireCurrent();
                host.Bind(http, endpoint, ProtocolHostMode.PilotProtocol);
                http.RequestServices.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.LegacyPilot);
                if (endpoint == OpenIddictServerEndpointType.Token)
                {
                    await PilotHttpBoundary.RunAsync(http, next, request);
                    return;
                }
                await next(http);
                request.RequireCurrent();
                return;
            }
            publishedMachine = await RunOwnedAsync(http, next, endpoint, request, deviceOutput);
        }
        if (publishedMachine && endpoint == OpenIddictServerEndpointType.Token && !deadline.Expired && !request.Token.IsCancellationRequested)
        {
            http.Items.Add(MachinePublication, http);
        }
    }

    /// <summary>Installs the marker in the actual fresh scope used by authentication, native stores and endpoint decisions.</summary>
    private static async Task<bool> RunOwnedAsync(HttpContext http, RequestDelegate next, OpenIddictServerEndpointType endpoint, ProtocolStorageRequest original, Devices.DevicePublication deviceOutput)
    {
        var machine = false;
        var published = await ProtocolHttpBoundary.RunAsync(http, http.RequestServices.GetRequiredService<IServiceScopeFactory>(),
            original, async (_, scope, token) =>
            {
                var request = scope.Services.GetRequiredService<ProtocolHostRequest>();
                request.Bind(http, endpoint, ProtocolHostMode.Owned);
                var cors = scope.Services.GetRequiredService<ProtocolProfiles>().Managed;
                if (ProtocolEndpoint.RejectTransport(http, endpoint))
                {
                    await deviceOutput.FreezeAsync(http);
                    return ProtocolResponseOutcome.ReadOnly;
                }
                if (cors && request.IsRevocation)
                {
                    return await Revocation.RevocationSession.RunAsync(http, scope, next, request, deviceOutput, token);
                }
                if (cors && request.IsIntrospection)
                {
                    return await Introspection.IntrospectionSession.RunAsync(http, scope, next, request, deviceOutput, token);
                }
                if (cors && await Devices.DeviceEndpoint.TryAsync(http, scope, endpoint, deviceOutput, token) is { } device)
                {
                    return device;
                }
                if (cors && await ManagedBrowserCors.PreflightAsync(http, scope, token))
                {
                    return ProtocolResponseOutcome.ReadOnly;
                }
                var origin = cors ? await ManagedBrowserCors.MetadataAsync(http, endpoint, scope, token) : null;
                await next(http);
                if (origin is not null)
                {
                    ManagedBrowserCors.RequireHeaders(http, origin);
                }
                return Claim(http, request, endpoint, out machine);
            });
        return published && machine;
    }

    /// <summary>Requires actual native completion and the private administrator issuance permit before admitting success bytes.</summary>
    private static ProtocolResponseOutcome Claim(HttpContext http, ProtocolHostRequest request, OpenIddictServerEndpointType endpoint, out bool machine)
    {
        machine = false;
        var outer = request.Outer ?? throw ProtocolStorageOwner.Unavailable();
        request.RequireInferred(outer);
        if (endpoint == OpenIddictServerEndpointType.EndSession && IssuerLogoutFlow.Find(outer.Transaction) is { } logout)
        {
            return logout.Claim(outer);
        }
        if (ManagedIssuanceCoordinator.Claim(http, outer, out machine))
        {
            return ProtocolResponseOutcome.Committed;
        }
        if (ManagedEntryPublication.Claim(http, outer))
        {
            return ProtocolResponseOutcome.Committed;
        }
        if (ManagedCacheCoordinator.Claim(http, outer))
        {
            return ProtocolResponseOutcome.Committed;
        }
        if (UserInfo.UserInfoCoordinator.Claim(http, outer))
        {
            return ProtocolResponseOutcome.VerifiedUserInfo;
        }
        if (NativeErrorCoordinator.Claim(http, outer))
        {
            return ProtocolResponseOutcome.VerifiedNativeError;
        }
        if (outer.IsRejected)
        {
            return ProtocolResponseOutcome.NativeError;
        }
        if (endpoint is OpenIddictServerEndpointType.Configuration or OpenIddictServerEndpointType.JsonWebKeySet)
        {
            return outer.IsRequestHandled && !outer.IsRequestSkipped ? ProtocolResponseOutcome.ReadOnly : throw ProtocolStorageOwner.Unavailable();
        }
        if (endpoint == OpenIddictServerEndpointType.PushedAuthorization)
        {
            AdministratorIssuanceCoordinator.ClaimPublication(http, outer);
        }
        else
        {
            AdministratorIssuanceCoordinator.ClaimEndpointPublication(http);
        }
        return ProtocolResponseOutcome.Committed;
    }
}
