using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Keeps native password/role behavior while prohibiting Identity's plaintext factor token fallback.</summary>
internal sealed class PlatformIdentityStore(PlatformDbContext database, FactorStore factors, IdentityErrorDescriber errors)
    : UserStore<PlatformUser>(database, errors)
{

    /// <summary>Reserves every retired subject across ordinary, bootstrap and explicit-ID creation, including callers without an ambient transaction.</summary>
    public override async Task<IdentityResult> CreateAsync(PlatformUser user, CancellationToken cancellationToken = default)
    {
        await using var owned = Context.Database.CurrentTransaction is null ? await Context.Database.BeginTransactionAsync(cancellationToken) : null;
        await PilotProtocolGate.AcquireAsync((PlatformDbContext)Context, cancellationToken);
        if (await Context.Set<ClosedAccountSubject>().AnyAsync(row => row.SubjectId == user.Id, cancellationToken))
        {
            return IdentityResult.Failed(ErrorDescriber.ConcurrencyFailure());
        }
        var result = await base.CreateAsync(user, cancellationToken);
        if (owned is not null && result.Succeeded)
        {
            await owned.CommitAsync(cancellationToken);
        }
        return result;
    }

    /// <summary>Prevents native account updates from releasing the username or reviving credentials while deletion remains pending.</summary>
    public override async Task<IdentityResult> UpdateAsync(PlatformUser user, CancellationToken cancellationToken = default)
    {
        if (await ClosedAccountSubject.ExistsAsync((PlatformDbContext)Context, user.Id, cancellationToken))
        {
            return IdentityResult.Failed(ErrorDescriber.ConcurrencyFailure());
        }
        return await base.UpdateAsync(user, cancellationToken);
    }

    /// <summary>Dispatches native authenticator reading through the protected factor adapter.</summary>
    public override Task<string?> GetAuthenticatorKeyAsync(PlatformUser user, CancellationToken cancellationToken = default) => factors.ReadAsync(user, cancellationToken);
    /// <summary>Dispatches native verified authenticator installation through the protected factor adapter.</summary>
    public override Task SetAuthenticatorKeyAsync(PlatformUser user, string key, CancellationToken cancellationToken = default) => factors.WriteAsync(user, key, cancellationToken);
    /// <summary>Dispatches native recovery replacement through the protected factor adapter.</summary>
    public override Task ReplaceCodesAsync(PlatformUser user, IEnumerable<string> recoveryCodes, CancellationToken cancellationToken = default) => factors.ReplaceAsync(user, recoveryCodes, cancellationToken);
    /// <summary>Dispatches native single-use recovery redemption through the protected factor adapter.</summary>
    public override Task<bool> RedeemCodeAsync(PlatformUser user, string code, CancellationToken cancellationToken = default) => factors.RedeemAsync(user, code, cancellationToken);
    /// <summary>Dispatches native recovery counting through the protected factor adapter.</summary>
    public override Task<int> CountCodesAsync(PlatformUser user, CancellationToken cancellationToken = default) => factors.CountAsync(user, cancellationToken);

    /// <summary>Rejects reserved token writes even when reached through UserManager.SetAuthenticationTokenAsync.</summary>
    public override Task SetTokenAsync(PlatformUser user, string loginProvider, string name, string? value, CancellationToken cancellationToken = default)
    {
        RejectReserved(loginProvider);
        return base.SetTokenAsync(user, loginProvider, name, value, cancellationToken);
    }

    /// <summary>Rejects reserved token reads instead of treating legacy plaintext as usable factor material.</summary>
    public override Task<string?> GetTokenAsync(PlatformUser user, string loginProvider, string name, CancellationToken cancellationToken = default)
    {
        RejectReserved(loginProvider);
        return base.GetTokenAsync(user, loginProvider, name, cancellationToken);
    }

    /// <summary>Prevents generic token removal from bypassing the governed factor lifecycle.</summary>
    public override Task RemoveTokenAsync(PlatformUser user, string loginProvider, string name, CancellationToken cancellationToken = default)
    {
        RejectReserved(loginProvider);
        return base.RemoveTokenAsync(user, loginProvider, name, cancellationToken);
    }

    /// <summary>Restricts generic provider IDs to canonical ASCII, excluding framework brackets and provider-collation aliases.</summary>
    private static void RejectReserved(string provider)
    {
        if (string.IsNullOrEmpty(provider) || provider.Any(character =>
            character is not (>= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9' or '.' or '_' or '-')))
        {
            throw new FactorUnavailableException();
        }
    }
}
