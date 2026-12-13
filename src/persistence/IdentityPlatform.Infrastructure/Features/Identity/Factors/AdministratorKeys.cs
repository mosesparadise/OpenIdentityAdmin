using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Binds one native key to the verified administrator and current app generation, including zero-counter devices.</summary>
internal sealed class AdministratorKeys(PlatformDbContext database, FactorProtection protection, TimeProvider clock,
    UserManager<PlatformUser> users)
{
    /// <summary>Reconciles the protected binding with the native key under the original account lock.</summary>
    internal async Task<PasskeyBinding?> ReadAsync(CeremonyTransaction transaction, CeremonyAccount account)
    {
        transaction.RequireContext(database);
        account.RequireManager(users, transaction);
        var row = await database.Set<AdministratorPasskey>().SingleOrDefaultAsync(item => item.UserId == account.User.Id, transaction.Token);
        if (row is null)
        {
            return null;
        }
        var material = protection.Unprotect(row.Binding, account.User.Id, account.Enrollment.FactorGeneration, FactorProtection.Passkey);
        var binding = JsonSerializer.Deserialize<PasskeyBinding>(material);
        if (row.UserId != account.User.Id || binding is null || binding.After <= 0 ||
            await users.GetPasskeysAsync(account.User) is not [var stored] || PasskeyBinding.Identify(stored) != binding.Fingerprint)
        {
            throw new FactorUnavailableException();
        }
        return binding with
        {
            After = Math.Max(binding.After, row.InvalidatedThrough)
        };
    }

    /// <summary>Removes the old administrator key on successful app replacement, including recovery on a lost device.</summary>
    internal async Task RetireAsync(CeremonyTransaction transaction, CeremonyAccount account)
    {
        account.RequireManager(users, transaction);
        var row = await database.Set<AdministratorPasskey>().SingleOrDefaultAsync(item => item.UserId == account.User.Id, transaction.Token);
        if (row is not null)
        {
            foreach (var key in await users.GetPasskeysAsync(account.User))
            {
                if (!(await users.RemovePasskeyAsync(account.User, key.CredentialId)).Succeeded)
                {
                    throw new FactorUnavailableException();
                }
            }
            await PasskeyPersistence.RequireAsync(database, account.User.Id, null, null, transaction.Token);
            database.Remove(row);
            CeremonyAudit.Add(database, CeremonyEvent.PasskeyRemoved, true, account.User.Id, clock.GetUtcNow().ToUnixTimeSeconds());
        }
    }

    /// <summary>Stages the verified native successor and its encrypted binding as a unit.</summary>
    internal async Task ChangeAsync(CeremonyTransaction transaction, CeremonyAccount account, PasskeyBinding? current, UserPasskeyInfo? next)
    {
        account.RequireManager(users, transaction);
        var successor = await PasskeyPersistence.StoreAsync(database, users, account.User, current, next, transaction.Token);
        var previous = database.Set<AdministratorPasskey>().Local.SingleOrDefault(row => row.UserId == account.User.Id);
        if (successor is null)
        {
            database.Remove(previous ?? throw new FactorUnavailableException());
        }
        else
        {
            var binding = Protect(account, successor.Invalidate(clock));
            if (previous is null)
            {
                database.Add(new AdministratorPasskey { UserId = account.User.Id, Binding = binding });
            }
            else
            {
                previous.Binding = binding;
            }
        }
    }

    /// <summary>Advances both the native counter and a cross-replica watermark only for the previously verified key.</summary>
    internal async Task AcceptAsync(CeremonyTransaction transaction, CeremonyAccount account, PasskeyBinding binding,
        UserPasskeyInfo key, PasskeyTicket ticket)
    {
        account.RequireManager(users, transaction);
        var count = key.SignCount;
        var row = database.Set<AdministratorPasskey>().Local.Single(item => item.UserId == account.User.Id);
        if (!(await users.AddOrUpdatePasskeyAsync(account.User, key)).Succeeded || !(await users.ResetAccessFailedCountAsync(account.User)).Succeeded)
        {
            throw new FactorUnavailableException();
        }
        await PasskeyPersistence.RequireAsync(database, account.User.Id, binding.Fingerprint, count, transaction.Token);
        row.Binding = Protect(account, binding.Invalidate(clock, ticket.Issued));
        account.Authentication.Failures = 0;
        account.Authentication.LockoutUntil = null;
    }

    /// <summary>Uses an administrator-only purpose tied to the active app generation.</summary>
    private string Protect(CeremonyAccount account, PasskeyBinding binding) => protection.Protect(
        JsonSerializer.Serialize(binding), account.User.Id, account.Enrollment.FactorGeneration, FactorProtection.Passkey);
}
