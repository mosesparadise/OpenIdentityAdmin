using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Infrastructure.Features.Identity.Journeys;

/// <summary>Requires fresh password and replay-protected app proof for every administrator passkey change.</summary>
internal sealed class AdministratorPasskeyManagement(PlatformDbContext database, NativeOperation operation, CeremonyClock clock,
    TimeProvider time, UserManager<PlatformUser> users, IPasskeyHandler<PlatformUser> handler, AdministratorKeys keys,
    CeremonyReplayLedger ledger, CeremonyBudget budget, JourneyRevocation revocation)
{
    /// <summary>Builds creation options under the current owner lock without writing a credential or new session.</summary>
    internal async Task<Creation?> PrepareAsync(HttpContext context, JourneySessionCandidate source)
    {
        var plan = new CeremonyLockPlan(false, false, [], [source.UserId]);
        await using var transaction = await CeremonyTransaction.OpenAsync(database, operation, plan, context.RequestAborted);
        var account = await CeremonyAccount.LoadAsync(database, transaction, source.UserId);
        var proof = await JourneySessionProof.ReadAsync(database, users, clock, transaction, account, source);
        if (proof is null)
        {
            return null;
        }
        var current = await keys.ReadAsync(transaction, account);
        var entity = new PasskeyUserEntity
        {
            Id = account.User.Id,
            Name = account.User.UserName!,
            DisplayName = account.User.UserName!
        };
        var options = await handler.MakeCreationOptionsAsync(entity, context);
        proof.RequireCurrent(transaction, account, clock.Now);
        return new(options.CreationOptionsJson, options.AttestationState ?? throw new FactorUnavailableException(), current is not null);
    }

    /// <summary>Verifies the signed-in owner under lock and leaves the existing key intact until all proofs succeed.</summary>
    internal async Task<bool> ChangeAsync(HttpContext context, JourneySessionCandidate source, PasskeyTicket ticket, PasskeyChange change)
    {
        var plan = new CeremonyLockPlan(true, true, [], [source.UserId]);
        await using var transaction = await CeremonyTransaction.OpenAsync(database, operation, plan, context.RequestAborted);
        var account = await CeremonyAccount.LoadAsync(database, transaction, source.UserId);
        var proof = await JourneySessionProof.ReadAsync(database, users, clock, transaction, account, source);
        if (proof is null || !ticket.Current(time) || !await budget.OpenAsync(transaction, account))
        {
            return false;
        }
        var current = await keys.ReadAsync(transaction, account);
        var action = change.Remove ? CeremonyEvent.PasskeyRemoved :
            current is null ? CeremonyEvent.PasskeyAdded : CeremonyEvent.PasskeyReplaced;
        if (!await AuthorizeAsync(transaction, account, change))
        {
            await budget.FailAsync(transaction, account);
            await transaction.CommitAsync(action, false, source.UserId, clock.Now, clock);
            return false;
        }
        var next = change.Remove ? null : await PasskeyPersistence.AttestAsync(handler, users, account.User, context, ticket.State, change.Credential);
        if (change.Remove ? current is null : next is null)
        {
            await transaction.CommitAsync(action, false, source.UserId, clock.Now, clock);
            return false;
        }
        proof.RequireCurrent(transaction, account, clock.Now);
        await keys.ChangeAsync(transaction, account, current, next);
        await RotateAsync(transaction, account);
        await transaction.CommitPasskeyAsync(action, account, ticket, time, clock, proof);
        return true;
    }

    /// <summary>Reserves the current factor code in the same ledger as sign-in, recovery and other sensitive actions.</summary>
    private async Task<bool> AuthorizeAsync(CeremonyTransaction transaction, CeremonyAccount account, PasskeyChange change)
    {
        var generation = account.Enrollment.FactorGeneration;
        var password = await CeremonyPassword.VerifyAsync(users, budget, clock, transaction, account, AdministratorPolicy.Passkey, change.Password);
        if (password is null || !await ledger.CanReserveAsync(transaction, account, generation, change.AppCode) ||
            !await ledger.VerifyActiveAsync(transaction, account, change.AppCode) || !clock.Observe(account.Authentication, out var now))
        {
            return false;
        }
        password.RequireCurrent(transaction, account, AdministratorPolicy.Passkey, now);
        await ledger.ReserveAsync(transaction, account, generation, change.AppCode, now);
        return true;
    }

    /// <summary>Invalidates prior privilege and outstanding interactions while retaining the active app and recovery codes.</summary>
    private async Task RotateAsync(CeremonyTransaction transaction, CeremonyAccount account)
    {
        account.Authentication.Generation = checked(account.Authentication.Generation + 1);
        account.Enrollment.Revision = checked(account.Enrollment.Revision + 1);
        account.Authentication.Failures = 0;
        account.Authentication.LockoutUntil = null;
        if (!(await users.ResetAccessFailedCountAsync(account.User)).Succeeded || !(await users.UpdateSecurityStampAsync(account.User)).Succeeded)
        {
            throw new FactorUnavailableException();
        }
        await database.SaveChangesAsync(transaction.Token);
        await revocation.RevokeAsync(transaction, account);
    }

    /// <summary>Supplies native options for the device and separate private state for issuer protection.</summary>
    internal sealed record Creation(string Options, string State, bool Registered);
}
