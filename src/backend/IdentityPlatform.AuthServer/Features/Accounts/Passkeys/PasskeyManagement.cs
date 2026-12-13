using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.Passkeys;

/// <summary>Registers, replaces or removes the signed-in ordinary owner's single native passkey.</summary>
internal sealed class PasskeyManagement(FactorService factors, PasskeyTickets tickets, OrdinaryVault vault)
{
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
            var key = change.Remove ? null : await PasskeyPersistence.AttestAsync(
                owner.Scope.Services.GetRequiredService<IPasskeyHandler<PlatformUser>>(), owner.Manager, owner.User, context, ticket.State, change.Credential);
            if (change.Remove ? active.Passkey is null : key is null)
            {
                await vault.SaveAsync(owner.Db, active, owner.Token);
                return null;
            }
            var action = change.Remove ? Removed : active.Passkey is null ? Added : Replaced;
            active.Passkey = await PasskeyPersistence.StoreAsync(owner.Db, owner.Manager, owner.User, active.Passkey, key, owner.Token);
            await owner.RotateAsync(active, action, vault);
            if (!tickets.Current(ticket))
            {
                throw new FactorUnavailableException();
            }
            return action;
        }, token);
}

/// <summary>Holds creation options and a session-bound protected ticket for one page render.</summary>
internal sealed record PasskeyForm(string Options, string Ticket, bool Registered, bool Administrator = false);
