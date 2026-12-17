using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.AuthServer.Features.Protocol.Hosting;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.AuthServer.Features.Protocol.PilotReplay;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.Ownership;

/// <summary>Forwards the installed native server dispatcher only within explicitly owned protocol storage.</summary>
internal sealed class OwnedServerDispatcher(OpenIddictServerDispatcher native, ProtocolStorageOwner owner, IServiceProvider services) : IOpenIddictServerDispatcher
{
    /// <summary>Preserves native event types/outcomes and nested cancellation; the enclosing request owns final cleanup.</summary>
    public ValueTask DispatchAsync<TContext>(TContext context) where TContext : OpenIddictServerEvents.BaseContext
    {
        ArgumentNullException.ThrowIfNull(context);
        if (services.GetService<ProtocolHostRequest>() is { } host && ProtocolStorageAmbient.Current is null)
        {
            return DispatchUnownedAsync(context, host);
        }
        return ProtocolStorageDispatch.RunAsync(owner, () => context.CancellationToken,
            token => context.CancellationToken = token, () => DispatchNativeAsync(context));
    }

    /// <summary>Preserves only the explicitly selected pilot transport or the outer unknown-path inference without activating owned stores.</summary>
    private async ValueTask DispatchUnownedAsync<TContext>(TContext context, ProtocolHostRequest host) where TContext : OpenIddictServerEvents.BaseContext
    {
        owner.RequireNeverActivated();
        host.RequireUnowned(context);
        var exchange = PilotExchange.Current;
        exchange?.Before(context);
        if (context is OpenIddictServerEvents.ProcessSignInContext signIn && PilotExchange.Candidate(signIn))
        {
            await services.GetRequiredService<PilotIssuanceCoordinator>().RunAsync(signIn);
        }
        else
        {
            await native.DispatchAsync(context);
        }
        exchange?.After(context);
        owner.RequireNeverActivated();
        if (context is OpenIddictServerEvents.ProcessRequestContext request)
        {
            host.RequireInferred(request);
        }
    }

    /// <summary>Preserve device and logout ownership before selecting managed or fixed-client dispatch.</summary>
    private ValueTask DispatchNativeAsync<TContext>(TContext context) where TContext : OpenIddictServerEvents.BaseContext
    {
        if (services.GetService<ProtocolHostRequest>() is { } resource && (resource.IsIntrospection || resource.IsRevocation))
        {
            if (context is OpenIddictServerEvents.ProcessRequestContext management)
            {
                resource.Track(management);
            }
            return native.DispatchAsync(context);
        }
        if (Devices.DeviceNative.Owns(context.Transaction))
        {
            return native.DispatchAsync(context);
        }
        if (services.GetService<IssuerLogoutEnabled>() is not null)
        {
            if (context is OpenIddictServerEvents.ValidateEndSessionRequestContext endSession)
            {
                return IssuerLogoutFlow.ValidateAsync(endSession, () => native.DispatchAsync(endSession));
            }
            if (context is OpenIddictServerEvents.ProcessSignOutContext signOut)
            {
                return (IssuerLogoutFlow.Find(context.Transaction) ?? throw ProtocolStorageOwner.Unavailable())
                    .SignOutAsync(signOut, () => native.DispatchAsync(signOut));
            }
        }
        if (context is OpenIddictServerEvents.ProcessRequestContext request && services.GetService<AdministratorAccountIssuanceEnabled>() is not null)
        {
            services.GetService<ProtocolHostRequest>()?.Track(request);
            return NativeErrorOrigin.TrackAsync(request, () => AdministratorPassthrough.TrackAsync(request, () => native.DispatchAsync(request)));
        }
        if (context is OpenIddictServerEvents.ValidateUserInfoRequestContext userInfo && services.GetService<ProtocolProfiles>() is { Managed: true })
        {
            return UserInfo.UserInfoAdmission.ValidateAsync(userInfo, () => native.DispatchAsync(userInfo));
        }
        return ManagedApplications.Setup.Managed(context, services) ? DispatchManagedAsync(context) : DispatchSharedAsync(context);
    }

    /// <summary>Handle fixed administrator issuance and shared error and token events before native dispatch.</summary>
    private ValueTask DispatchSharedAsync<TContext>(TContext context) where TContext : OpenIddictServerEvents.BaseContext
    {
        if (context is OpenIddictServerEvents.ProcessSignInContext signIn &&
            (signIn.EndpointType == OpenIddictServerEndpointType.PushedAuthorization ||
                (signIn.EndpointType is OpenIddictServerEndpointType.Authorization or OpenIddictServerEndpointType.Token &&
                    services.GetService<AdministratorAccountIssuanceEnabled>() is not null)) &&
            signIn.ClientId == AdministratorProtocolIdentity.ClientId && services.GetService<AdministratorIssuanceCoordinator>() is { } coordinator)
        {
            return coordinator.RunAsync(signIn);
        }
        if (context is OpenIddictServerEvents.ProcessErrorContext or OpenIddictServerEvents.ProcessChallengeContext &&
            NativeErrorOrigin.Find(context.Transaction) is not null && services.GetService<NativeErrorCoordinator>() is { } errors)
        {
            return errors.RunAsync((OpenIddictServerEvents.BaseRequestContext)(object)context);
        }
        if (context is OpenIddictServerEvents.ValidateAuthorizationRequestContext validation && NativeErrorOrigin.Find(context.Transaction) is { } origin)
        {
            return origin.ObserveValidationAsync(validation, () => native.DispatchAsync(validation));
        }
        return context is OpenIddictServerEvents.GenerateTokenContext generation
            ? NativeTokenObservations.GenerateAsync(generation, () => native.DispatchAsync(context)) : native.DispatchAsync(context);
    }

    /// <summary>Delegates managed validation and issuance while leaving common error and token events to the shared dispatcher.</summary>
    private ValueTask DispatchManagedAsync<TContext>(TContext context) where TContext : OpenIddictServerEvents.BaseContext
    {
        if (context is OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext push)
        {
            return ManagedPush.ValidateAsync(push, () => native.DispatchAsync(push));
        }
        if (context is OpenIddictServerEvents.ValidateAuthorizationRequestContext managedValidation)
        {
            return ManagedAdmission.ObserveAsync(managedValidation, () => native.DispatchAsync(managedValidation));
        }
        if (context is OpenIddictServerEvents.HandleAuthorizationRequestContext authorization &&
            ManagedAdmission.Find(context.Transaction) is { } admission)
        {
            return admission.HandleAsync(authorization, () => native.DispatchAsync(authorization));
        }
        if (context is OpenIddictServerEvents.ValidateTokenRequestContext managedToken)
        {
            return ManagedTokenAdmission.ValidateAsync(managedToken, () => native.DispatchAsync(managedToken));
        }
        if (context is OpenIddictServerEvents.ProcessSignInContext managedSignIn)
        {
            return managedSignIn.EndpointType == OpenIddictServerEndpointType.PushedAuthorization ||
                managedSignIn.EndpointType == OpenIddictServerEndpointType.Authorization && ManagedAdmission.Find(context.Transaction) is { Demand.Cached: false }
                ? services.GetRequiredService<ManagedCacheCoordinator>().RunAsync(managedSignIn)
                : services.GetRequiredService<ManagedIssuanceCoordinator>().RunAsync(managedSignIn);
        }
        return DispatchSharedAsync(context);
    }
}
