using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Admits a discoverable user-verified assertion to the ordinary ledger without an Identity application cookie.</summary>
internal sealed class PasskeyAdmission(IServiceScopeFactory factory, TimeProvider clock, PasskeyTickets tickets, OrdinaryVault vault)
{
    /// <summary>Charges the shared sign-in window before native verification and publishes only a committed session.</summary>
    internal async Task<string?> VerifyAsync(HttpContext context, PasskeyTicket ticket, string credential, string? previous, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            if (!await request.RunAsync(factory, OrdinaryPasswordBudget.ChargeAsync))
            {
                return null;
            }
            var receipt = await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync(scope, async (db, ct) =>
            {
                using var native = scope.Services.GetRequiredService<NativeOperation>().Enter(ct);
                var handler = scope.Services.GetRequiredService<IPasskeyHandler<PlatformUser>>();
                var result = await handler.PerformAssertionAsync(new()
                {
                    HttpContext = context,
                    AssertionState = ticket.State,
                    CredentialJson = credential
                });
                if (!result.Succeeded || !result.Passkey.IsUserVerified || !result.User.TwoFactorEnabled ||
                    !await OrdinarySessionAdmission.EligibleAsync(scope, db, result.User, ct) ||
                    !await PilotAccountLock.AcquireAsync(db, result.User.Id, result.User.SecurityStamp, ct))
                {
                    return null;
                }
                return await AdmitAsync(scope, db, result.User, result.Passkey, ticket, previous, ct);
            }, current));
            return receipt?.Current(clock) == true ? receipt.Id : null;
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Orders successful challenges across replicas even for synced credentials whose signature counter never advances.</summary>
    private async Task<OrdinarySessionReceipt?> AdmitAsync(ProtocolStorageScope scope, PlatformDbContext db, PlatformUser user,
        UserPasskeyInfo key, PasskeyTicket ticket, string? previous, CancellationToken token)
    {
        var active = await vault.ReadAsync(db, user.Id, token);
        if (active?.Passkey is not { } registered || registered.Fingerprint != OrdinaryPasskey.Identify(key) ||
            ticket.Issued <= registered.After || !tickets.Current(ticket))
        {
            return null;
        }
        var count = key.SignCount;
        var manager = scope.Services.GetRequiredService<UserManager<PlatformUser>>();
        if (!(await manager.AddOrUpdatePasskeyAsync(user, key)).Succeeded || !(await manager.ResetAccessFailedCountAsync(user)).Succeeded)
        {
            throw new FactorUnavailableException();
        }
        await PasskeyPersistence.RequireAsync(db, user.Id, registered.Fingerprint, count, token);
        active.Pending = null;
        active.Passkey = registered.Invalidate(clock, ticket.Issued);
        await vault.SaveAsync(db, active, token);
        var receipt = await OrdinarySessionLedger.StartAsync(db, user, previous, clock, token, active);
        if (receipt is null || receipt != await OrdinarySessionAdmission.ReadAsync(scope, db, receipt.Id, token) || !tickets.Current(ticket))
        {
            throw new FactorUnavailableException();
        }
        return receipt;
    }
}
