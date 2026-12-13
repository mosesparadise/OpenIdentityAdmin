using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Completes an owner’s single-use mailbox action while holding the governance and issuance fences.</summary>
internal sealed class RecoveryRedemption(IServiceScopeFactory factory, TimeProvider clock)
{
    private const string User = "User", Reset = "UserPasswordRecovered", Confirmed = "UserRecoveryAddressConfirmed";

    /// <summary>Resolves a valid privately posted proof before acquiring issuer locks, then revalidates it inside the write transaction.</summary>
    internal async Task<bool> CompleteAsync(string code, string? password, CancellationToken token, bool selfService = false)
    {
        if (!RecoveryTokenProvider.TryRead(code, out var id, out var proof))
        {
            return false;
        }
        await using var lookup = factory.CreateAsyncScope();
        var database = lookup.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var candidate = await database.Set<RecoveryRequest>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, token);
        if (candidate is null || candidate.SelfService != selfService || candidate.Consumed || candidate.ConfirmAddress != (password is null) ||
            candidate.ExpiresAt <= clock.GetUtcNow().ToUnixTimeSeconds() || !candidate.Accepts(proof))
        {
            return false;
        }
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => RedeemAsync(scope, candidate, code, password, current));
        }
        catch (UserProfileRejected) { return false; }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Serializes with credential publication and commits revocation only with a verified native password update.</summary>
    private static async ValueTask<bool> RedeemAsync(ProtocolStorageScope scope, RecoveryRequest original, string code,
        string? password, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var db = (PlatformDbContext)scope.Owner.Database;
        await scope.Owner.RunAsync(current => new ValueTask(new CeremonyLocks(db).AcquireAsync(
            new CeremonyLockPlan(true, false, [], []), current)), token, write: true);
        await AdministratorProtocolLocks.AcquireProfileAsync(scope.Owner, token);
        var changed = await scope.Owner.RunAsync(async current =>
        {
            await PilotProtocolGate.AcquireAsync(db, current);
            await UnlockTarget.RequireAsync(db, string.Empty, original.UserId, current);
            return await UpdateAsync(scope, db, original, code, password, current);
        }, token, write: true);
        if (!changed)
        {
            return false;
        }
        if (password is not null)
        {
            await DisablementGrants.RevokeAsync(scope, original.UserId, token);
            await scope.Owner.RunAsync(async current =>
            {
                await DisablementGrants.RequireRevokedAsync(db, original.UserId, current);
                return true;
            }, token);
        }
        if (scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds() >= original.ExpiresAt)
        {
            return false;
        }
        await transaction.CommitAsync(token);
        return true;
    }

    /// <summary>Rechecks the request generation, invokes the native password or email manager and records consumption and audit together.</summary>
    private static async Task<bool> UpdateAsync(ProtocolStorageScope scope, PlatformDbContext db, RecoveryRequest original,
        string code, string? password, CancellationToken token)
    {
        var row = await db.Set<RecoveryRequest>().SingleOrDefaultAsync(request => request.Id == original.Id, token);
        if (row is null || row.UserId != original.UserId || row.ConfirmAddress != (password is null) || row.Consumed)
        {
            return false;
        }
        using var active = scope.Services.GetRequiredService<NativeOperation>().Enter(token);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(db, token);
        var user = await manager.FindByIdAsync(row.UserId);
        if (user is null || user.Id != row.UserId || row.SelfService != original.SelfService || row.Binding != original.Binding)
        {
            return false;
        }
        var result = password is null ? await manager.ConfirmEmailAsync(user, code) : await manager.ResetPasswordAsync(user, code, password);
        if (!result.Succeeded || scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds() >= row.ExpiresAt)
        {
            return false;
        }
        // A delivery acknowledgement can advance Revision while Identity hashes the new password.
        // Only consume the verified request generation. A lost race rolls back the native change.
        var revision = Guid.NewGuid();
        var consumed = await db.Set<RecoveryRequest>().Where(item => item.UserId == original.UserId &&
                item.Id == original.Id && item.Binding == original.Binding && !item.Consumed && item.Verifier == original.Verifier)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.Consumed, true)
                .SetProperty(item => item.Verifier, (string?)null).SetProperty(item => item.Revision, revision), token);
        if (consumed != 1)
        {
            return false;
        }
        if (password is not null)
        {
            if (user.TwoFactorEnabled)
            {
                var vault = scope.Services.GetRequiredService<OrdinaryVault>();
                if (await vault.ReadAsync(db, user.Id, token) is { Passkey: { } key } material)
                {
                    material.Passkey = key.Invalidate(scope.Owner.Clock);
                    await vault.SaveAsync(db, material, token);
                }
            }
            await AccountSessionRevocation.RevokeAsync(db, user.Id, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), token);
        }
        await IdentityChangeAudit.SaveAsync(db, user.Id, user.Id, User, password is null ? Confirmed : Reset, row.Id,
            scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), token);
        return true;
    }
}
