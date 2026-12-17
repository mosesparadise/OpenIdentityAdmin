using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Records only completed native validation; locked cache/decision children independently recheck current persisted policy.</summary>
internal sealed class ManagedAdmission : ManagedCacheAdmission
{
    private readonly OpenIddictServerEvents.ValidateAuthorizationRequestContext validation;
    private OpenIddictServerEvents.HandleAuthorizationRequestContext? handoff;
    internal override ManagedDemand Demand
    {
        get;
    }

    internal ManagedEndpointParent? Parent
    {
        get; private set;
    }

    /// <summary>Retains exact actual validation and its immutable restored intent after native handlers return normally.</summary>
    private ManagedAdmission(OpenIddictServerEvents.ValidateAuthorizationRequestContext validation, ManagedDemand demand)
    {
        this.validation = validation;
        Demand = demand;
    }

    /// <summary>Finds only a private receipt minted around the actual native dispatcher.</summary>
    internal static ManagedAdmission? Find(OpenIddictServerTransaction transaction) =>
        transaction.GetProperty<ManagedAdmission>(typeof(ManagedAdmission).FullName!);

    private OpenIddictServerEvents.HandleAuthorizationRequestContext? denial;

    /// <summary>Preserves the native callback validation proof for the exact managed request.</summary>
    internal static ValueTask ObserveAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context, Func<ValueTask> native) =>
        (NativeErrorOrigin.Find(context.Transaction) ?? throw ProtocolStorageOwner.Unavailable())
            .ObserveValidationAsync(context, () => ValidateAsync(context, native));

    /// <summary>Resolves silent login and stale proof before anonymous caching or endpoint passthrough.</summary>
    internal async ValueTask HandleAsync(OpenIddictServerEvents.HandleAuthorizationRequestContext context, Func<ValueTask> native)
    {
        if (denial is not null || handoff is not null || context.IsRequestSkipped || context.IsRequestHandled || context.IsRejected ||
            !ReferenceEquals(context.Transaction, validation.Transaction) || !Demand.Matches(context.Request))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (Demand.Silent)
        {
            await ManagedFreshness.RequireClientAsync(context.Transaction, this);
        }
        else if (!ManagedFreshness.Expired(context.Transaction, this))
        {
            await native();
            return;
        }
        denial = context;
        context.Reject(OpenIddictConstants.Errors.LoginRequired);
    }

    /// <summary>Accepts only the original login denial, with no intervening handoff or mutation of the request.</summary>
    internal bool AllowsDenial(OpenIddictServerEvents.ApplyAuthorizationResponseContext context) =>
        denial is { IsRejected: true, IsRequestHandled: false, IsRequestSkipped: false, Error: OpenIddictConstants.Errors.LoginRequired } &&
        ReferenceEquals(context.Transaction, denial.Transaction) && handoff is null && context.Response.Error == denial.Error &&
        Demand.Matches(denial.Request);

    /// <summary>Rejects unsupported native-valid requests before the cache pipeline can create any artifacts.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ValidateAuthorizationRequestContext context, Func<ValueTask> native)
    {
        await native();
        if (context.IsRejected || context.IsRequestHandled || context.IsRequestSkipped)
        {
            return;
        }
        var demand = ManagedDemand.Read(context.Request);
        if (demand is null || context.RedirectUri != demand.Callback || Find(context.Transaction) is not null)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        context.Transaction.SetProperty(typeof(ManagedAdmission).FullName!, new ManagedAdmission(context, demand));
    }

    /// <summary>Observes the actual native passthrough instead of accepting a manually skipped request as endpoint authority.</summary>
    internal async ValueTask ObservePassthroughAsync(OpenIddictServerEvents.HandleAuthorizationRequestContext context, Func<ValueTask> native)
    {
        if (handoff is not null || !ReferenceEquals(context.Transaction, validation.Transaction) || context.IsRequestHandled || context.IsRequestSkipped || context.IsRejected)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        Parent = new ManagedEndpointParent(context.Transaction.GetHttpRequest()!.HttpContext);
        await native();
        Parent.RequireEmpty();
        if (!context.IsRequestSkipped || context.IsRequestHandled || context.IsRejected || !Demand.Matches(context.Request))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        handoff = context;
    }

    /// <summary>Requires the actual completed native authorization handoff on the original restored request.</summary>
    internal bool HasHandoff => handoff is { IsRequestSkipped: true, IsRequestHandled: false, IsRejected: false } && Demand.Matches(handoff.Request);

    /// <summary>Requires original successful validation and exact currently locked native registration on both cache and resume paths.</summary>
    internal override bool Allows(OpenIddictServerTransaction transaction, ManagedRegistration? registration) =>
        registration is not null && (!registration.RequirePar || Demand.Cached) && (!Demand.Offline || registration.Offline) && registration.ClientId == Demand.ClientId && registration.Redirects.Contains(Demand.Callback, StringComparer.Ordinal) &&
        ReferenceEquals(validation.Transaction, transaction) && ReferenceEquals(validation, transaction.GetProperty<OpenIddictServerEvents.ValidateAuthorizationRequestContext>(
            typeof(OpenIddictServerEvents.ValidateAuthorizationRequestContext).FullName!)) &&
        !validation.IsRejected && !validation.IsRequestHandled && !validation.IsRequestSkipped &&
        validation.RedirectUri == Demand.Callback && Demand.Matches(transaction.Request ?? throw ProtocolStorageOwner.Unavailable());
}
