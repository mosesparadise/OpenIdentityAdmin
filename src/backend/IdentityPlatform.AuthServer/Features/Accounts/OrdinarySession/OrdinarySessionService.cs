using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Issues and resolves only the dedicated issuer account-page session.</summary>
internal sealed class OrdinarySessionService(IServiceScopeFactory factory, TimeProvider clock, DummyPassword dummy)
{
    private const int PasswordLength = 256;

    /// <summary>Charges the deployment window before lookup and publishes only a committed, current session handle.</summary>
    internal async Task<string?> SignInAsync(string username, string password, string? previousHandle, CancellationToken token) =>
        (await BeginAsync(username, password, previousHandle, token))?.Session?.Id;

    /// <summary>Separates password-only admission from partial proof for an enrolled owner.</summary>
    internal async Task<OrdinarySessionAdmission.Admission?> BeginAsync(string username, string password, string? previousHandle, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        OrdinarySessionAdmission.Admission result;
        try
        {
            if (!await request.RunAsync(factory, OrdinaryPasswordBudget.ChargeAsync) || username.Length is 0 or > UserDirectoryRules.UserNameLength ||
                password.Length is 0 or > PasswordLength)
            {
                return null;
            }
            result = await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync(scope,
                (db, ct) => OrdinarySessionAdmission.StartAsync(scope, db, username, password, previousHandle, ct), current));
        }
        finally { await request.DrainAsync(); }
        if (result.Dummy)
        {
            dummy.Verify(password);
        }
        return result.Session?.Current(clock) == true || result.Challenge is not null ? result : null;
    }

    /// <summary>Checks current subject, credential, privilege and session state before disclosing the username.</summary>
    internal async Task<string?> GetUsernameAsync(string? handle, CancellationToken token) =>
        (await CurrentAsync(handle, token))?.Username;

    /// <summary>Includes the verified assurance level for choosing the owner's available settings.</summary>
    internal async Task<OrdinarySessionReceipt?> CurrentAsync(string? handle, CancellationToken token)
    {
        if (!OrdinarySessionPolicy.IsHandle(handle))
        {
            return null;
        }
        var receipt = await WithSessionAsync((scope, db, current) => OrdinarySessionAdmission.ReadAsync(scope, db, handle!, current), token);
        return receipt?.Current(clock) == true ? receipt : null;
    }

    /// <summary>Revokes just the current confirmed handle and commits the corresponding sanitized audit.</summary>
    internal Task<bool> SignOutAsync(string? handle, CancellationToken token) => OrdinarySessionPolicy.IsHandle(handle)
        ? WithSessionAsync((scope, db, current) => OrdinarySessionLedger.EndAsync(db, handle!, scope.Owner.Clock, current), token)
        : Task.FromResult(false);

    /// <summary>Drains the original owned request even when a transaction, timeout or storage operation fails.</summary>
    private async Task<T> WithSessionAsync<T>(Func<ProtocolStorageScope, PlatformDbContext, CancellationToken, Task<T>> work,
        CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            return await request.RunAsync(factory, (scope, current) => AccountTransaction.LockedAsync(scope, (db, ct) => work(scope, db, ct), current));
        }
        finally { await request.DrainAsync(); }
    }
}

/// <summary>Carries the committed ordinary account observation only until the original session expires.</summary>
internal sealed record OrdinarySessionReceipt(string Id, string Username, long Issued, long Expires, bool Enrolled)
{
    /// <summary>Checks the original closed-open validity interval, including at publication after cleanup.</summary>
    internal bool Current(TimeProvider clock)
    {
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        return now >= Issued && now < Expires;
    }
}
