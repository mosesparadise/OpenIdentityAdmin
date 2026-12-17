using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Shared proof of completed native validation before creating an anonymous managed request token.</summary>
internal abstract class ManagedCacheAdmission
{
    internal abstract ManagedDemand Demand
    {
        get;
    }

    /// <summary>Require the original transaction and exact currently locked registration.</summary>
    internal abstract bool Allows(OpenIddictServerTransaction transaction, ManagedRegistration? registration);
}

/// <summary>Retain proof of a single validated push and consume its credential before native request generation.</summary>
internal sealed class ManagedPush : ManagedCacheAdmission
{
    private readonly OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext validation;
    private string? secret;
    internal override ManagedDemand Demand
    {
        get;
    }

    /// <summary>Only completed native authentication can supply the transient Basic credential.</summary>
    private ManagedPush(OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext validation, ManagedDemand demand, string secret)
    {
        this.validation = validation;
        Demand = demand;
        this.secret = secret;
    }

    /// <summary>Find the original receipt in the native transaction.</summary>
    internal static ManagedPush? Find(OpenIddictServerTransaction transaction) =>
        transaction.GetProperty<ManagedPush>(typeof(ManagedPush).FullName!);

    /// <summary>Strip the authenticated secret before the native server captures the authorization parameters.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext context, Func<ValueTask> native)
    {
        await native();
        if (context.IsRejected || context.IsRequestHandled || context.IsRequestSkipped)
        {
            return;
        }
        var credential = context.Request.ClientSecret;
        context.Request.ClientSecret = null;
        if (!ManagedPushTransport.Candidate(context) || string.IsNullOrEmpty(credential) || Find(context.Transaction) is not null ||
            ManagedDemand.Read(context.Request) is not { Cached: false, Silent: false } demand || demand.Callback != context.RedirectUri)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        context.Transaction.SetProperty(typeof(ManagedPush).FullName!, new ManagedPush(context, demand, credential));
    }

    /// <summary>Bind the native validation context, presenter, scope, redirect and exact authenticated transport.</summary>
    internal override bool Allows(OpenIddictServerTransaction transaction, ManagedRegistration? registration) =>
        registration is { RequirePar: true } && (!Demand.Offline || registration.Offline) &&
        registration.ClientId == Demand.ClientId && registration.Redirects.Contains(Demand.Callback, StringComparer.Ordinal) &&
        ReferenceEquals(validation.Transaction, transaction) && ReferenceEquals(validation,
            transaction.GetProperty<OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext>(
                typeof(OpenIddictServerEvents.ValidatePushedAuthorizationRequestContext).FullName!)) &&
        !validation.IsRejected && !validation.IsRequestHandled && !validation.IsRequestSkipped &&
        validation.RedirectUri == Demand.Callback && Demand.Matches(transaction.Request ?? throw ProtocolStorageOwner.Unavailable());

    /// <summary>Close a rotation race by checking the active secret and native ID again under governance.</summary>
    internal async ValueTask AuthenticateAsync(ProtocolStorageScope scope, ManagedRegistration registration, CancellationToken token)
    {
        var credential = Interlocked.Exchange(ref secret, null);
        var manager = scope.Services.GetRequiredService<IOpenIddictApplicationManager>();
        var client = await manager.FindByIdAsync(registration.ApplicationId, token);
        if (client is null || credential is null || !await ProtocolStorageRows.ReloadAsync(scope, client, token) ||
            await manager.GetClientIdAsync(client, token) != Demand.ClientId || !await manager.ValidateClientSecretAsync(client, credential, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
