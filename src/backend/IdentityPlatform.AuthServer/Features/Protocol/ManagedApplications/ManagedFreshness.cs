using IdentityPlatform.AuthServer.Features.Protocol.Denials;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.AspNetCore;
using OpenIddict.Server;

namespace IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;

/// <summary>Uses bound proof only to constrain a fresh managed login. A previous session never authorizes a new request.</summary>
internal static class ManagedFreshness
{
    /// <summary>Checks the currently permitted callback and scopes before returning login_required without caching or issuing cookies.</summary>
    internal static async ValueTask RequireClientAsync(OpenIddictServerTransaction transaction, ManagedAdmission admission)
    {
        var factory = transaction.GetHttpRequest()!.HttpContext.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var demand = admission.Demand;
        await ProtocolStorageChild.RunAsync(factory, async (scope, token) =>
        {
            await using var phase = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
            NativeErrorOrigin.RecordPhase(transaction, scope.Owner);
            await ManagedRegistration.LockAsync(scope, token);
            var registration = await ManagedRegistration.ReadAsync(scope, demand.ClientId, token);
            if (!admission.Allows(transaction, registration))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            await ManagedScopePolicy.CaptureAsync(scope, demand.ClientId, demand.Scopes, demand.Scopes, token);
            ProtocolStorageAmbient.Current!.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(registration!.ExpiresAt));
            await phase.CommitAsync(token);
            return true;
        });
    }

    /// <summary>Retains the result of the actual validated cached request for a possible pre-handoff denial only.</summary>
    internal static void Record(OpenIddictServerTransaction transaction, ManagedTokenBinding binding) =>
        transaction.SetProperty(typeof(ManagedFreshness).FullName!, binding);

    /// <summary>Zero requests a new ceremony. A positive age also bounds the time spent on MFA and approval.</summary>
    internal static bool Expired(OpenIddictServerTransaction transaction, ManagedAdmission admission)
    {
        var demand = admission.Demand;
        if (!demand.Cached || demand.MaximumAge is not > 0)
        {
            return false;
        }
        var binding = transaction.GetProperty<ManagedTokenBinding>(typeof(ManagedFreshness).FullName!);
        if (binding is null || !admission.Allows(transaction, binding.Registration) || binding.Row.DemandDigest != demand.Digest ||
            ManagedBrowser.Read(transaction.GetHttpRequest()!.HttpContext) is not { } browser ||
            binding.Row.BrowserDigest != ManagedLoginRules.Digest(browser))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var row = binding.Row;
        var request = ProtocolStorageAmbient.Current!.Request;
        var now = ManagedLoginRules.Observe(request.Clock, Math.Max(row.ObservedAt, binding.Registration.ObservedAt));
        request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(Math.Min(row.ExpiresAt, binding.Registration.ExpiresAt)));
        return row.State == ManagedLoginState.Approved && now - row.PasswordVerifiedAt > demand.MaximumAge;
    }

    /// <summary>Enforces the inclusive age limit through final publication without overflowing on very large limits.</summary>
    internal static void Restrict(ManagedDemand demand, ManagedLoginInteraction row)
    {
        if (demand.MaximumAge is > 0 && row.PasswordVerifiedAt is { } proof && demand.MaximumAge < row.ExpiresAt - proof)
        {
            ProtocolStorageAmbient.Current!.Request.RestrictPublication(DateTimeOffset.FromUnixTimeSeconds(proof + demand.MaximumAge.Value + 1));
        }
    }
}
