using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Issues and resolves only the dedicated issuer account-page session.</summary>
internal sealed class OrdinarySessionService(IServiceScopeFactory factory, TimeProvider clock, DummyPassword dummy,
    IOptions<OrdinarySessionPolicy> policy)
{
    private const int PasswordLength = 256;

    /// <summary>Charges the deployment window before lookup and publishes only a committed, current session handle.</summary>
    internal async Task<string?> SignInAsync(string username, string password, string? previousHandle, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        OrdinarySessionAdmission.Admission result;
        try
        {
            if (!await request.RunAsync(factory, ChargeAsync) || username.Length is 0 or > UserDirectoryRules.UserNameLength ||
                password.Length is 0 or > PasswordLength)
            {
                return null;
            }
            result = await request.RunAsync(factory, (scope, current) => LockedAsync(scope,
                (db, ct) => OrdinarySessionAdmission.StartAsync(scope, db, username, password, previousHandle, ct), current));
        }
        finally { await request.DrainAsync(); }
        if (result.Dummy)
        {
            dummy.Verify(password);
        }
        return result.Session?.Current(clock) == true ? result.Session.Id : null;
    }

    /// <summary>Checks current subject, credential, privilege and session state before disclosing the username.</summary>
    internal async Task<string?> GetUsernameAsync(string? handle, CancellationToken token)
    {
        if (!OrdinarySessionPolicy.IsHandle(handle))
        {
            return null;
        }
        var receipt = await WithSessionAsync((scope, db, current) => OrdinarySessionAdmission.ReadAsync(scope, db, handle!, current), token);
        return receipt?.Current(clock) == true ? receipt.Username : null;
    }

    /// <summary>Revokes just the current confirmed handle and commits the corresponding sanitized audit.</summary>
    internal Task<bool> SignOutAsync(string? handle, CancellationToken token) => OrdinarySessionPolicy.IsHandle(handle)
        ? WithSessionAsync((scope, db, current) => OrdinarySessionLedger.EndAsync(db, handle!, scope.Owner.Clock, current), token)
        : Task.FromResult(false);

    /// <summary>Uses an atomic conditional update of the migration-seeded row for every eligible password-form submission.</summary>
    private async ValueTask<bool> ChargeAsync(ProtocolStorageScope scope, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var admitted = await scope.Owner.RunAsync(async current =>
        {
            var db = (PlatformDbContext)scope.Owner.Database;
            var now = clock.GetUtcNow().ToUnixTimeSeconds();
            var cutoff = now - OrdinarySessionPolicy.WindowSeconds;
            var limit = policy.Value.AttemptsPerMinute;
            return await db.Set<OrdinarySignInWindow>().Where(row => row.Id == OrdinarySignInWindow.Singleton &&
                    row.StartedAt <= now && (row.StartedAt <= cutoff || row.Attempts < limit))
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Attempts, row => row.StartedAt <= cutoff ? 1 : row.Attempts + 1)
                    .SetProperty(row => row.StartedAt, row => row.StartedAt <= cutoff ? now : row.StartedAt), current) == 1;
        }, token, write: true);
        await transaction.CommitAsync(token);
        return admitted;
    }

    /// <summary>Drains the original owned request even when a transaction, timeout or storage operation fails.</summary>
    private async Task<T> WithSessionAsync<T>(Func<ProtocolStorageScope, PlatformDbContext, CancellationToken, Task<T>> work,
        CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => LockedAsync(scope, (db, ct) => work(scope, db, ct), current));
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Serializes account and credential decisions with governance, profile changes, revocation and native issuance.</summary>
    private static async ValueTask<T> LockedAsync<T>(ProtocolStorageScope scope, Func<PlatformDbContext, CancellationToken, Task<T>> work,
        CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var db = (PlatformDbContext)scope.Owner.Database;
        var value = await scope.Owner.RunAsync(async current =>
        {
            await new CeremonyLocks(db).AcquireAsync(new CeremonyLockPlan(true, false, [], [], profile: true), current);
            await PilotProtocolGate.AcquireAsync(db, current);
            return await work(db, current);
        }, token, write: true);
        await transaction.CommitAsync(token);
        return value;
    }
}

/// <summary>Carries the committed ordinary account observation only until the original session expires.</summary>
internal sealed record OrdinarySessionReceipt(string Id, string Username, long Issued, long Expires)
{
    /// <summary>Checks the original closed-open validity interval, including at publication after cleanup.</summary>
    internal bool Current(TimeProvider clock)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return now >= Issued && now < Expires;
    }
}
