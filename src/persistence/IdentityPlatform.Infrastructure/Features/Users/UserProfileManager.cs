using System.Security.Claims;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Runs native Identity validation, normalization and saves on the editor's active cancellable transaction.</summary>
internal sealed class UserProfileManager(IUserStore<PlatformUser> store, IOptions<IdentityOptions> options,
    IPasswordHasher<PlatformUser> hasher, IEnumerable<IUserValidator<PlatformUser>> validators,
    IEnumerable<IPasswordValidator<PlatformUser>> passwordValidators, ILookupNormalizer normalizer, IdentityErrorDescriber errors,
    IServiceProvider services, ILogger<UserManager<PlatformUser>> logger, NativeOperation operation)
    : UserManager<PlatformUser>(store, options, hasher, validators, passwordValidators, normalizer, errors, services, logger)
{
    protected override CancellationToken CancellationToken => operation.Token.CanBeCanceled ? operation.Token : throw new InvalidOperationException();

    /// <summary>Requires the guarded EF Identity store and the exact same database and transaction cancellation as the write lease.</summary>
    internal void RequireContext(PlatformDbContext database, CancellationToken token)
    {
        operation.RequireContext(database, token);
        if (Store is not PlatformIdentityStore native || !ReferenceEquals(native.Context, database))
        {
            throw new InvalidOperationException();
        }
    }

    /// <summary>Adds only the approved claim through the native Identity store and checks the tracked user's concurrency stamp in the same save.</summary>
    internal async Task AssignClaimAsync(PlatformUser user, Claim claim)
    {
        var native = (PlatformIdentityStore)Store;
        await native.AddClaimsAsync(user, [claim], CancellationToken);
        UserProfileWriter.RequireSuccess(await native.UpdateAsync(user, CancellationToken), ErrorDescriber);
    }

    /// <summary>Clears both native failure fields in one store update while preserving the security stamp.</summary>
    internal async Task UnlockAsync(PlatformUser user)
    {
        var native = (PlatformIdentityStore)Store;
        await native.SetLockoutEndDateAsync(user, null, CancellationToken);
        await native.ResetAccessFailedCountAsync(user, CancellationToken);
        UserProfileWriter.RequireSuccess(await native.UpdateAsync(user, CancellationToken), ErrorDescriber);
    }

    /// <summary>Uses the native store's concurrency check without revalidating unrelated legacy profile text.</summary>
    internal async Task DisableAsync(PlatformUser user)
    {
        var native = (PlatformIdentityStore)Store;
        user.IsEnabled = false;
        await native.SetSecurityStampAsync(user, Guid.NewGuid().ToString(), CancellationToken);
        UserProfileWriter.RequireSuccess(await native.UpdateAsync(user, CancellationToken), ErrorDescriber);
    }
}
