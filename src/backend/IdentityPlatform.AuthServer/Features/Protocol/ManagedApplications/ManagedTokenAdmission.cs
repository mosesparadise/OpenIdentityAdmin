using IdentityPlatform.AuthServer.Features.Protocol.ClientAssertions;
using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore;
using OpenIddict.Abstractions;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Records complete native client-secret, redirect and PKCE validation and the actual token endpoint passthrough.</summary>
internal sealed class ManagedTokenAdmission
{
    private readonly OpenIddictServerEvents.ValidateTokenRequestContext validation;
    private readonly string binding;
    private OpenIddictServerEvents.HandleTokenRequestContext? handoff;

    internal OfflineRedemption? Renewal
    {
        get; private set;
    }
    internal MachineGrant? Machine
    {
        get; private set;
    }
    internal ManagedEndpointParent? Parent
    {
        get; private set;
    }

    /// <summary>Captures only the successful actual native validation dispatcher return.</summary>
    private ManagedTokenAdmission(OpenIddictServerEvents.ValidateTokenRequestContext validation)
    {
        this.validation = validation;
        binding = ManagedConsumption.Parameters(validation.Request);
    }

    /// <summary>Finds the private validation receipt associated with this original native transaction.</summary>
    internal static ManagedTokenAdmission? Find(OpenIddictServerTransaction transaction) => transaction.GetProperty<ManagedTokenAdmission>(typeof(ManagedTokenAdmission).FullName!);

    /// <summary>Preserves native validation before recording any application endpoint authority.</summary>
    internal static async ValueTask ValidateAsync(OpenIddictServerEvents.ValidateTokenRequestContext context, Func<ValueTask> native)
    {
        await native();
        if (context.IsRejected || context.IsRequestHandled || context.IsRequestSkipped)
        {
            return;
        }
        if (!(context.Request.IsAuthorizationCodeGrantType() || context.Request.IsRefreshTokenGrantType() || context.Request.IsClientCredentialsGrantType()) || !ManagedDemand.Candidate(context.ClientId) || Find(context.Transaction) is not null)
        {
            context.Reject(OpenIddictConstants.Errors.InvalidRequest);
            return;
        }
        var admission = new ManagedTokenAdmission(context);
        if (context.Request.IsRefreshTokenGrantType())
        {
            admission.Renewal = await OfflineRedemption.ConsumeAsync(context);
            if (admission.Renewal is null)
            {
                context.Reject(OpenIddictConstants.Errors.InvalidGrant);
                return;
            }
        }
        if (context.Request.IsClientCredentialsGrantType())
        {
            var factory = context.Transaction.GetHttpRequest()!.HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>();
            var result = await ProtocolStorageChild.RunAsync(factory, async (scope, token) =>
            {
                await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
                NativeErrorOrigin.RecordPhase(context.Transaction, scope.Owner);
                await ManagedRegistration.LockAsync(scope, token);
                var grant = await ReadMachineAsync(scope, context.Transaction, token);
                await transaction.CommitAsync(token);
                return grant;
            });
            admission.Machine = result.Grant;
            if (result.Error is { } error)
            {
                context.Reject(error);
                return;
            }
        }
        context.Transaction.SetProperty(typeof(ManagedTokenAdmission).FullName!, admission);
    }

    /// <summary>Admits the original Basic request or its current native signed assertion under the same registration lock.</summary>
    internal static ValueTask<(MachineGrant? Grant, string? Error)> ReadMachineAsync(ProtocolStorageScope scope, OpenIddictServerTransaction transaction, CancellationToken token)
    {
        var assertion = ManagedAssertionReceipt.Find(transaction);
        if (transaction.Request is not { } request || (request.ClientAssertion is not null || assertion is not null) &&
            (assertion is null || !ManagedAssertionTransport.MatchesGrant(transaction, request.ClientId, OpenIddictConstants.GrantTypes.ClientCredentials) || !assertion.IsCurrent(transaction)))
        {
            return ValueTask.FromResult<(MachineGrant?, string?)>((null, OpenIddictConstants.Errors.InvalidClient));
        }
        return MachineGrant.ReadAsync(scope, request, token, assertion?.Stored);
    }

    /// <summary>Requires normal return from the installed native passthrough; manually setting skipped never satisfies this receipt.</summary>
    internal async ValueTask ObserveAsync(OpenIddictServerEvents.HandleTokenRequestContext context, Func<ValueTask> native)
    {
        if (handoff is not null || context.IsRejected || context.IsRequestHandled || context.IsRequestSkipped ||
            !ReferenceEquals(context.Transaction, validation.Transaction))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        Parent = new ManagedEndpointParent(context.Transaction.GetHttpRequest()!.HttpContext);
        await native();
        Parent.RequireEmpty();
        handoff = context;
        if (!Current())
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Requires original validated request identity and unchanged native parameters through eventual publication.</summary>
    internal bool Current() => (validation.Request.ClientAssertion is null || ManagedAssertionReceipt.Find(validation.Transaction)?.IsCurrent(validation.Transaction) == true) &&
        !validation.IsRejected && !validation.IsRequestHandled && !validation.IsRequestSkipped &&
        handoff is { IsRequestSkipped: true, IsRejected: false, IsRequestHandled: false } &&
        ReferenceEquals(validation.Request, handoff.Request) && binding == ManagedConsumption.Parameters(validation.Request) &&
        ReferenceEquals(validation, validation.Transaction.GetProperty<OpenIddictServerEvents.ValidateTokenRequestContext>(typeof(OpenIddictServerEvents.ValidateTokenRequestContext).FullName!));
}
