using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.Authenticator;

/// <summary>Resolves an exact current owner under the same locks used by password admission, reset and deletion.</summary>
internal sealed class FactorService(IServiceScopeFactory factory, TimeProvider clock, FactorTickets tickets, OrdinaryVault vault)
{
    /// <summary>Only a current password challenge and unused app code may create a two-step session.</summary>
    internal async Task<string?> VerifyAsync(string? cookie, string code, string? previous, CancellationToken token)
    {
        var challenge = tickets.Read(cookie);
        if (challenge is null)
        {
            return null;
        }
        return await CompleteAsync(challenge, code, previous, token);
    }

    /// <summary>Shares only the app verification step. External proof never becomes a password or recovery ticket.</summary>
    internal async Task<string?> CompleteAsync(AppChallenge challenge, string code, string? previous, CancellationToken token,
        Func<FactorOwner, Task<bool>>? current = null, long deadline = long.MaxValue)
    {
        var receipt = await RunAsync(null, challenge, async owner =>
        {
            if (clock.GetUtcNow().ToUnixTimeSeconds() >= deadline || current is not null && !await current(owner))
            {
                return null;
            }
            var active = owner.Active!;
            if (!await active.VerifyAsync(owner.Manager, owner.User, owner.Access, code, owner.Token))
            {
                await owner.FailAsync();
                return null;
            }
            active.Pending = null;
            await owner.ResetAsync();
            await vault.SaveAsync(owner.Db, active, owner.Token);
            var session = await OrdinarySessionLedger.StartAsync(owner.Db, owner.User, previous, clock, owner.Token, active);
            if (session is null || clock.GetUtcNow().ToUnixTimeSeconds() >= deadline || session != await OrdinarySessionAdmission.ReadAsync(owner.Scope, owner.Db, session.Id, owner.Token))
            {
                throw new FactorUnavailableException();
            }
            return session;
        }, token);
        return receipt?.Current(clock) == true && clock.GetUtcNow().ToUnixTimeSeconds() < deadline ? receipt.Id : null;
    }

    /// <summary>Requires an authenticated account session for maintenance or an isolated password challenge for lost-device recovery.</summary>
    internal Task<string[]?> ChangeAsync(string? handle, PasswordChallenge? challenge, FactorChange change, CancellationToken token)
    {
        if (challenge is null && !OrdinarySessionPolicy.IsHandle(handle) || challenge is not null && change.Regenerate)
        {
            return Task.FromResult<string[]?>(null);
        }
        return RunAsync(handle, challenge, async owner =>
        {
            if (!tickets.Current(change.Key.Issued) || challenge is null && !await owner.PasswordAsync(change.Password))
            {
                return null;
            }
            var selected = await owner.ProveAsync(change, challenge is not null);
            if (selected is null)
            {
                await owner.FailAsync();
                return null;
            }
            var codes = await owner.CommitAsync(selected, change.Action(owner.Active is not null, challenge is not null), vault);
            if (!tickets.Current(change.Key.Issued))
            {
                throw new FactorUnavailableException();
            }
            return codes;
        }, token);
    }

    /// <summary>Requires the exact live session and a verified authenticator before exposing passkey management.</summary>
    internal Task<T?> EnrolledAsync<T>(string? handle, bool password, Func<FactorOwner, Task<T?>> work, CancellationToken token)
        where T : class => OrdinarySessionPolicy.IsHandle(handle)
            ? RunAsync(handle, null, owner => owner.Active is null ? Task.FromResult<T?>(null) : work(owner), token, password)
            : Task.FromResult<T?>(null);

    /// <summary>Charges the shared password window before any new password check, then drains all transaction-owned scopes.</summary>
    private async Task<T?> RunAsync<T>(string? handle, AppChallenge? challenge, Func<FactorOwner, Task<T?>> work,
        CancellationToken token, bool password = true) where T : class
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            if (password && challenge is null && !await request.RunAsync(factory, OrdinaryPasswordBudget.ChargeAsync))
            {
                return null;
            }
            return await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync<T?>(scope, async (db, ct) =>
            {
                using var native = scope.Services.GetRequiredService<NativeOperation>().Enter(ct);
                var owner = await ResolveAsync(scope, db, handle, challenge, ct);
                if (owner is null)
                {
                    return null;
                }
                var result = await work(owner);
                if (result is not null && clock.GetUtcNow().ToUnixTimeSeconds() >= owner.Expires)
                {
                    throw new FactorUnavailableException();
                }
                return result;
            }, current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Checks the native stamp, assurance and current factor generation again before using private material.</summary>
    private async Task<FactorOwner?> ResolveAsync(ProtocolStorageScope scope, PlatformDbContext db, string? handle,
        AppChallenge? challenge, CancellationToken token)
    {
        var session = challenge is null ? await OrdinarySessionLedger.FindAsync(db, handle!, clock, token) : null;
        var id = challenge?.Subject ?? session?.UserId;
        if (id is null)
        {
            return null;
        }
        var user = await db.Users.SingleOrDefaultAsync(row => row.Id == id, token);
        if (user is null || user.Id != id || !await OrdinarySessionAdmission.EligibleAsync(scope, db, user, token) ||
            !await PilotAccountLock.AcquireAsync(db, id, user.SecurityStamp, token))
        {
            return null;
        }
        var active = await vault.ReadAsync(db, id, token);
        if (challenge is null ? session!.SecurityStamp != OrdinarySessionLedger.Binding(user, active) :
            active?.Pending != challenge.Id || user.SecurityStamp != challenge.Stamp || !tickets.Current(challenge.Issued))
        {
            return null;
        }
        var expires = session?.ExpiresAt ?? checked(challenge!.Issued + FactorTickets.Lifetime);
        return new(scope, db, user, active, expires, token);
    }
}

/// <summary>Holds the submitted proof for the lifetime of this request only.</summary>
internal sealed class FactorChange(SetupKey key, string password, string proof, string code, bool regenerate)
{
    internal SetupKey Key => key;
    internal string Password => password;
    internal string Proof => proof;
    internal string Code => code;
    internal bool Regenerate => regenerate;

    /// <summary>Derives the sanitized event from the verified workflow and prior enrollment.</summary>
    internal string Action(bool enrolled, bool recovered)
    {
        const string Enrolled = "OrdinaryAuthenticatorEnrolled", Replaced = "OrdinaryAuthenticatorReplaced";
        const string Recovery = "OrdinaryAuthenticatorRecovered", Codes = "OrdinaryRecoveryCodesRegenerated";
        return recovered ? Recovery : regenerate ? Codes : enrolled ? Replaced : Enrolled;
    }
}
