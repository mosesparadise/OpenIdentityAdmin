using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Registers, replaces or removes the signed-in ordinary owner's single native passkey.</summary>
internal sealed class PasskeyManagement(FactorService factors, PasskeyTickets tickets, OrdinaryVault vault)
{
    private const int MaxCredentialBytes = 900;
    private const string Added = "OrdinaryPasskeyAdded", Replaced = "OrdinaryPasskeyReplaced", Removed = "OrdinaryPasskeyRemoved";

    /// <summary>Uses only the verified subject and the native manager's existing credential exclusion list.</summary>
    internal Task<PasskeyForm?> PrepareAsync(HttpContext context, string? handle, CancellationToken token) =>
        factors.EnrolledAsync<PasskeyForm>(handle, false, async owner =>
        {
            var handler = owner.Scope.Services.GetRequiredService<IPasskeyHandler<PlatformUser>>();
            var entity = new PasskeyUserEntity
            {
                Id = owner.User.Id,
                Name = owner.User.UserName!,
                DisplayName = owner.User.UserName!
            };
            var options = await handler.MakeCreationOptionsAsync(entity, context);
            return new(options.CreationOptionsJson, tickets.Seal(handle!, options.AttestationState ?? throw new FactorUnavailableException()), owner.Active!.Passkey is not null);
        }, token);

    /// <summary>Requires current proof even if the session was opened with a passkey. Cancellation cannot remove an existing key.</summary>
    internal Task<string?> ChangeAsync(HttpContext context, string handle, PasskeyTicket ticket, PasskeyChange change, CancellationToken token) =>
        factors.EnrolledAsync<string>(handle, true, async owner =>
        {
            var active = owner.Active!;
            if (!tickets.Current(ticket) || !await owner.PasswordAsync(change.Password))
            {
                return null;
            }
            if (!await active.VerifyAsync(owner.Manager, owner.User, owner.Access, change.AppCode, owner.Token))
            {
                await owner.FailAsync();
                return null;
            }
            var key = change.Remove ? null : await AttestAsync(owner, context, ticket, change.Credential);
            if (change.Remove ? active.Passkey is null : key is null)
            {
                await vault.SaveAsync(owner.Db, active, owner.Token);
                return null;
            }
            var action = change.Remove ? Removed : active.Passkey is null ? Added : Replaced;
            await StoreAsync(owner, active, key);
            await owner.RotateAsync(active, action, vault);
            if (!tickets.Current(ticket))
            {
                throw new FactorUnavailableException();
            }
            return action;
        }, token);

    /// <summary>Verifies the complete ceremony before any native key is removed and rejects duplicate identifiers across owners.</summary>
    private static async Task<UserPasskeyInfo?> AttestAsync(FactorOwner owner, HttpContext context, PasskeyTicket ticket, string credential)
    {
        var handler = owner.Scope.Services.GetRequiredService<IPasskeyHandler<PlatformUser>>();
        var result = await handler.PerformAttestationAsync(new()
        {
            HttpContext = context,
            AttestationState = ticket.State,
            CredentialJson = credential
        });
        if (!result.Succeeded || result.Passkey.CredentialId.Length is 0 or > MaxCredentialBytes || !result.Passkey.IsUserVerified || result.UserEntity.Id != owner.User.Id ||
            await owner.Manager.FindByPasskeyIdAsync(result.Passkey.CredentialId) is not null)
        {
            return null;
        }
        return result.Passkey;
    }

    /// <summary>Applies manager operations in the audited transaction and verifies the exact persisted successor.</summary>
    private static async Task StoreAsync(FactorOwner owner, OrdinaryMaterial active, UserPasskeyInfo? next)
    {
        var existing = await owner.Manager.GetPasskeysAsync(owner.User);
        if (active.Passkey is { } bound)
        {
            if (existing.Count != 1 || OrdinaryPasskey.Identify(existing[0]) != bound.Fingerprint ||
                !(await owner.Manager.RemovePasskeyAsync(owner.User, existing[0].CredentialId)).Succeeded)
            {
                throw new FactorUnavailableException();
            }
        }
        else if (existing.Count != 0)
        {
            throw new FactorUnavailableException();
        }
        var fingerprint = next is null ? null : OrdinaryPasskey.Identify(next);
        var count = next?.SignCount;
        if (next is not null && !(await owner.Manager.AddOrUpdatePasskeyAsync(owner.User, next)).Succeeded)
        {
            throw new FactorUnavailableException();
        }
        await PasskeyPersistence.RequireAsync(owner.Db, owner.User.Id, fingerprint, count, owner.Token);
        active.Passkey = fingerprint is null ? null : new(fingerprint, active.Passkey?.After ?? 0);
    }
}

/// <summary>Holds creation options and a session-bound protected ticket for one page render.</summary>
internal sealed record PasskeyForm(string Options, string Ticket, bool Registered);

/// <summary>Holds sensitive input only for the lifetime of the single POST.</summary>
internal sealed class PasskeyChange(string password, string code, string credential, bool remove)
{
    internal string Password => password;
    internal string AppCode => code;
    internal string Credential => credential;
    internal bool Remove => remove;
}
