using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinaryRecovery;

/// <summary>Checks an ordinary owner's existing credential for a single account-page response and an optional mailbox challenge.</summary>
internal sealed class OwnerVerification(IServiceScopeFactory factory, ILookupNormalizer names, DummyPassword dummy, TimeProvider clock)
{
    private const string User = "User", Requested = "UserRecoveryAddressConfirmationRequested";

    /// <summary>Uses the shared sign-in budget before account lookup, including unknown names and requests for mail.</summary>
    internal async Task<bool> CheckAsync(string name, string password, string? email, CancellationToken token)
    {
        var request = new ProtocolStorageRequest(clock, token);
        try
        {
            if (!await request.RunAsync(factory, OrdinaryPasswordBudget.ChargeAsync))
            {
                return false;
            }
            var candidate = await FindAsync(name, token);
            if (candidate is null)
            {
                dummy.Verify(password);
                return false;
            }
            var result = await request.RunAsync(factory, (scope, current) => VerifyAsync(scope, candidate,
                password, email, current));
            if (result.IsNotAllowed)
            {
                dummy.Verify(password);
            }
            return result.Succeeded;
        }
        catch (UserProfileRejected) { dummy.Verify(password); return false; }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Resolves a normalized name without taking governance locks for absent credentials.</summary>
    private async Task<Candidate?> FindAsync(string name, CancellationToken token)
    {
        var normalized = names.NormalizeName(name);
        await using var lookup = factory.CreateAsyncScope();
        var db = lookup.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var account = await db.Users.AsNoTracking().Where(row => row.NormalizedUserName == normalized)
            .Select(row => new
            {
                row.Id,
                row.NormalizedUserName,
                row.SecurityStamp,
                row.IsEnabled,
                row.LockoutEnabled,
                row.TwoFactorEnabled,
                HasPassword = row.PasswordHash != null
            }).SingleOrDefaultAsync(token);
        if (account is null || account.NormalizedUserName != normalized || !account.IsEnabled || !account.HasPassword ||
            !account.LockoutEnabled || account.TwoFactorEnabled || string.IsNullOrEmpty(account.SecurityStamp))
        {
            return null;
        }
        return new(account.Id, normalized!, account.SecurityStamp);
    }

    /// <summary>Serializes profile and privilege changes with the native lockout decision and any resulting mail work.</summary>
    private static async ValueTask<SignInResult> VerifyAsync(ProtocolStorageScope scope, Candidate candidate, string password, string? email, CancellationToken token)
    {
        scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        var db = (PlatformDbContext)scope.Owner.Database;
        await scope.Owner.RunAsync(current => new ValueTask(new CeremonyLocks(db).AcquireAsync(
            new CeremonyLockPlan(true, false, [], []), current)), token, write: true);
        await AdministratorProtocolLocks.AcquireProfileAsync(scope.Owner, token);
        var result = await scope.Owner.RunAsync(async current =>
        {
            await UnlockTarget.RequireAsync(db, string.Empty, candidate.Id, current);
            if (!await PilotAccountLock.AcquireAsync(db, candidate.Id, candidate.Stamp, current))
            {
                return SignInResult.NotAllowed;
            }
            return await CheckNativeAsync(scope, db, candidate, password, email, current);
        }, token, write: true);
        await transaction.CommitAsync(token);
        return result;
    }

    /// <summary>Uses Identity's check-only password method, persists failed attempts, and binds success to the saved credential generation.</summary>
    private static async Task<SignInResult> CheckNativeAsync(ProtocolStorageScope scope, PlatformDbContext db, Candidate candidate,
        string password, string? email, CancellationToken token)
    {
        using var active = scope.Services.GetRequiredService<NativeOperation>().Enter(token);
        var signIn = scope.Services.GetRequiredService<SignInManager<PlatformUser>>();
        var user = await signIn.UserManager.FindByIdAsync(candidate.Id);
        if (user is null || user.Id != candidate.Id || user.NormalizedUserName != candidate.Name || user.SecurityStamp != candidate.Stamp ||
            !user.IsEnabled || !user.LockoutEnabled || user.TwoFactorEnabled || await OrdinaryVault.ExistsAsync(db, user.Id, token) || string.IsNullOrEmpty(user.PasswordHash))
        {
            return SignInResult.NotAllowed;
        }
        var result = await OrdinaryPasswordProof.CheckAsync(signIn, user, password);
        if (!result.Succeeded)
        {
            return result;
        }
        var saved = await OrdinaryPasswordProof.RequireSavedAsync(db, user, token);
        if (email is not null && email == saved.Email && RecoveryRequest.Bind(saved, confirmAddress: true) is { } binding)
        {
            await QueueAsync(db, saved.Id, binding, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), token);
        }
        return SignInResult.Success;
    }

    /// <summary>Coalesces repeats for this exact mailbox and queues a new generation with the owner's sanitized audit.</summary>
    private static async Task QueueAsync(PlatformDbContext db, string id, string binding, long now, CancellationToken token)
    {
        var row = await db.Set<RecoveryRequest>().SingleOrDefaultAsync(item => item.UserId == id, token);
        if (row is not null && row.UserId != id)
        {
            throw new InvalidDataException();
        }
        if (row is { ConfirmAddress: true, Consumed: false } && row.Binding == binding && row.ExpiresAt > now)
        {
            return;
        }
        if (row is null)
        {
            row = new RecoveryRequest { UserId = id, Binding = binding };
            db.Add(row);
        }
        row.Begin(binding, confirmAddress: true, now);
        await IdentityChangeAudit.SaveAsync(db, id, id, User, Requested, row.Id, now, token);
    }

    private sealed record Candidate(string Id, string Name, string Stamp);
}
