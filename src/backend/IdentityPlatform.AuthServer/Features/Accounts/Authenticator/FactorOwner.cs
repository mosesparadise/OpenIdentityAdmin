using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.AuthServer.Features.Accounts.Authenticator;

/// <summary>Operates on the tracked ordinary owner only inside a locked native transaction.</summary>
internal sealed class FactorOwner(ProtocolStorageScope scope, PlatformDbContext db, PlatformUser user, OrdinaryMaterial? active,
    long expires, CancellationToken token)
{
    internal ProtocolStorageScope Scope => scope;
    internal PlatformDbContext Db => db;
    internal PlatformUser User => user;
    internal OrdinaryMaterial? Active => active;
    internal long Expires => expires;
    internal CancellationToken Token => token;
    internal UserManager<PlatformUser> Manager => scope.Services.GetRequiredService<UserManager<PlatformUser>>();
    internal FactorAccess Access => scope.Services.GetRequiredService<FactorAccess>();

    /// <summary>Checks fresh password proof with the owner's own provider selected for native second-factor discovery.</summary>
    internal async Task<bool> PasswordAsync(string password)
    {
        if (password.Length is 0 or > SignInModel.MaximumPassword)
        {
            return false;
        }
        var signIn = scope.Services.GetRequiredService<SignInManager<PlatformUser>>();
        using var selection = active is null ? null : Access.SelectOrdinary(active, token);
        var result = await OrdinaryPasswordProof.CheckAsync(signIn, user, password);
        if (!result.Succeeded)
        {
            return false;
        }
        await OrdinaryPasswordProof.RequireSavedAsync(db, user, token);
        return true;
    }

    /// <summary>Checks the new app first so a mistyped code cannot spend the owner's remaining recovery proof.</summary>
    internal async Task<OrdinaryMaterial?> ProveAsync(FactorChange change, bool recovering)
    {
        var next = change.Regenerate ? active : new OrdinaryMaterial { Owner = user.Id, Seed = change.Key.Seed };
        if (next is null || !change.Regenerate && !await next.VerifyAsync(Manager, user, Access, change.Code, token))
        {
            return null;
        }
        if (active is null)
        {
            return !recovering && change.Proof.Length == 0 ? next : null;
        }
        if (!recovering)
        {
            return await active.VerifyAsync(Manager, user, Access, change.Proof, token) ? next : null;
        }
        using var selection = Access.SelectOrdinary(active, token);
        var redeemed = await Manager.RedeemTwoFactorRecoveryCodeAsync(user, change.Proof);
        return redeemed.Succeeded ? next : null;
    }

    /// <summary>Charges invalid proofs to native lockout and retires the partial challenge on lockout.</summary>
    internal async Task FailAsync()
    {
        Require(await Manager.AccessFailedAsync(user));
        if (active is not null && await Manager.IsLockedOutAsync(user))
        {
            active.Pending = null;
            await scope.Services.GetRequiredService<OrdinaryVault>().SaveAsync(db, active, token);
        }
    }

    /// <summary>Clears failed attempts only after completing authentication.</summary>
    internal async Task ResetAsync() => Require(await Manager.ResetAccessFailedCountAsync(user));

    /// <summary>Rotates credentials, all backup codes, session authority and the sanitized audit in the caller's transaction.</summary>
    internal async Task<string[]> CommitAsync(OrdinaryMaterial selected, string action, OrdinaryVault vault)
    {
        selected.Passkey = active?.Passkey;
        Require(await Manager.SetTwoFactorEnabledAsync(user, true));
        using var selection = Access.SelectOrdinary(selected, token);
        var codes = (await Manager.GenerateNewTwoFactorRecoveryCodesAsync(user, RecoveryVerifier.Count))?.ToArray();
        if (codes?.Length != RecoveryVerifier.Count || selected.Verifiers.Count != RecoveryVerifier.Count)
        {
            throw new FactorUnavailableException();
        }
        await RotateAsync(selected, action, vault);
        return codes;
    }

    /// <summary>Retires partial sign-ins and old sessions atomically with each ordinary credential mutation.</summary>
    internal async Task RotateAsync(OrdinaryMaterial selected, string action, OrdinaryVault vault)
    {
        const string Target = "User";
        var before = user.SecurityStamp;
        selected.Pending = null;
        selected.Passkey = selected.Passkey?.Invalidate(scope.Owner.Clock);
        await ResetAsync();
        Require(await Manager.UpdateSecurityStampAsync(user));
        await vault.SaveAsync(db, selected, token);
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        await AccountSessionRevocation.RevokeAsync(db, user.Id, now, token);
        await IdentityChangeAudit.SaveAsync(db, user.Id, user.Id, Target, action, Guid.NewGuid(), now, token);
        var saved = await OrdinaryPasswordProof.RequireSavedAsync(db, user, token);
        if (!saved.TwoFactorEnabled || saved.SecurityStamp == before || string.IsNullOrEmpty(saved.SecurityStamp))
        {
            throw new FactorUnavailableException();
        }
    }

    /// <summary>Prevents a failed native update from committing any partial changes.</summary>
    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new FactorUnavailableException();
        }
    }
}
