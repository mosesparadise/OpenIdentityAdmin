using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Federation;

/// <summary>Serializes linking, removal and provider admission with local password, privilege and deletion decisions.</summary>
internal sealed class FederationAccounts(IServiceScopeFactory factory, TimeProvider clock, FactorService factors, OrdinaryVault vault)
{
    private const string Provider = "IdentityPlatform.Oidc.v1";
    private const string Linked = "OrdinaryFederationLinked", Removed = "OrdinaryFederationRemoved";

    /// <summary>Discloses only whether the signed-in enrolled ordinary owner has a link.</summary>
    internal Task<LinkStatus?> ReadAsync(string? handle, CancellationToken token) =>
        factors.EnrolledAsync<LinkStatus>(handle, false, async owner => new(await ExistingAsync(owner) is not null), token);

    /// <summary>Checks local secrets even when another account already owns the returned identity.</summary>
    internal Task<string?> ChangeAsync(string handle, string? identity, string password, string code, long deadline, CancellationToken token) =>
        factors.EnrolledAsync<string>(handle, true, async owner =>
        {
            var active = owner.Active!;
            if (!await owner.PasswordAsync(password))
            {
                return null;
            }
            if (!await active.VerifyAsync(owner.Manager, owner.User, owner.Access, code, owner.Token))
            {
                await owner.FailAsync();
                return null;
            }
            var existing = await ExistingAsync(owner);
            if (identity is null ? existing is null : existing is not null || await LookupAsync(owner.Db, identity, owner.Token) is not null)
            {
                await vault.SaveAsync(owner.Db, active, owner.Token);
                return null;
            }
            var result = identity is null
                ? await owner.Manager.RemoveLoginAsync(owner.User, Provider, existing!)
                : await owner.Manager.AddLoginAsync(owner.User, new UserLoginInfo(Provider, identity, Provider));
            if (!result.Succeeded || await ExistingAsync(owner) != identity)
            {
                throw new FactorUnavailableException();
            }
            var action = identity is null ? Removed : Linked;
            await owner.RotateAsync(active, action, vault);
            if (clock.GetUtcNow().ToUnixTimeSeconds() >= deadline)
            {
                throw new FactorUnavailableException();
            }
            return action;
        }, token);

    /// <summary>Creates a new local second-factor interaction only for an exact existing link. No lookup by email.</summary>
    internal async Task<AppChallenge?> BeginAsync(string key, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            if (!await request.RunAsync(factory, OrdinaryPasswordBudget.ChargeAsync))
            {
                return null;
            }
            return await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync<AppChallenge?>(scope, async (db, ct) =>
            {
                var id = await LookupAsync(db, key, ct);
                if (id is null)
                {
                    return null;
                }
                var user = await db.Users.SingleOrDefaultAsync(row => row.Id == id, ct);
                if (user is null || user.Id != id || !user.TwoFactorEnabled ||
                    !await OrdinarySessionAdmission.EligibleAsync(scope, db, user, ct) ||
                    !await PilotAccountLock.AcquireAsync(db, id, user.SecurityStamp, ct))
                {
                    return null;
                }
                var active = await vault.ReadAsync(db, id, ct) ?? throw new FactorUnavailableException();
                var pending = Guid.NewGuid();
                active.Pending = pending;
                await vault.SaveAsync(db, active, ct);
                return new(id, user.SecurityStamp!, pending, clock.GetUtcNow().ToUnixTimeSeconds());
            }, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Rechecks the exact native link and pending generation while the app code is consumed.</summary>
    internal Task<string?> CompleteAsync(AppChallenge challenge, string key, long deadline, string code, string? previous, CancellationToken token) =>
        factors.CompleteAsync(challenge, code, previous, token, async owner => await ExistingAsync(owner) == key, deadline);

    /// <summary>Requires ordinal provider and key identity even under case-insensitive database collations.</summary>
    private static async Task<string?> LookupAsync(PlatformDbContext db, string key, CancellationToken token)
    {
        var row = await db.Set<IdentityUserLogin<string>>().AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.LoginProvider == Provider && entry.ProviderKey == key, token);
        return row is null || row.LoginProvider == Provider && row.ProviderKey == key ? row?.UserId : throw new FactorUnavailableException();
    }

    /// <summary>Refuses ambiguous ownership and verifies native writes independently of change tracking.</summary>
    private static async Task<string?> ExistingAsync(FactorOwner owner)
    {
        var row = await owner.Db.Set<IdentityUserLogin<string>>().AsNoTracking()
            .SingleOrDefaultAsync(entry => entry.UserId == owner.User.Id && entry.LoginProvider == Provider, owner.Token);
        return row is null || row.UserId == owner.User.Id && row.LoginProvider == Provider ? row?.ProviderKey : throw new FactorUnavailableException();
    }
}

/// <summary>Provides an explicit signed-in state without exposing the upstream identity.</summary>
internal sealed record LinkStatus(bool Linked);
