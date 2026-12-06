using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Clears an active native lockout and records the administrator decision in the same transaction.</summary>
internal static class UnlockWriter
{
    private const string User = "User", Unlocked = "UserUnlocked";

    /// <summary>Checks the reviewed tracked row before its concurrency-checked native update, then verifies the persisted fields.</summary>
    internal static ValueTask<UnlockView> StageAsync(ProtocolStorageScope scope, UnlockIntent intent, string actor,
        Guid correlation, DateTimeOffset expiry, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        await UnlockTarget.RequireAsync(db, actor, intent.Id, current);
        using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(db, current);
        var user = await manager.FindByIdAsync(intent.Id);
        var before = UnlockTarget.Observe(user, intent.Id, expiry, scope.Owner.Clock.GetUtcNow());
        if (!intent.Input.Confirmed || before.Version != intent.Version)
        {
            throw new UserProfileRejected(intent.Input.Confirmed ? UserProfileFailure.Stale : UserProfileFailure.Invalid);
        }
        if (!before.Details.Enabled || !before.Details.Locked)
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        var original = db.Entry(user!).CurrentValues.Clone();
        await manager.UnlockAsync(user!);
        var now = scope.Owner.Clock.GetUtcNow();
        if (before.Details.ExpiresAt <= now)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        await IdentityChangeAudit.SaveAsync(db, actor, intent.Id, User, Unlocked, correlation, now.ToUnixTimeSeconds(), current);
        var saved = await db.Users.AsNoTracking().SingleAsync(row => row.Id == intent.Id, current);
        var values = db.Entry(saved).CurrentValues;
        foreach (var field in original.Properties)
        {
            var valid = field.Name switch
            {
                nameof(saved.LockoutEnd) => saved.LockoutEnd is null,
                nameof(saved.AccessFailedCount) => saved.AccessFailedCount == 0,
                nameof(saved.ConcurrencyStamp) => saved.ConcurrencyStamp is { Length: > 0 } && !Equals(original[field], values[field]),
                _ => Equals(original[field], values[field])
            };
            if (!valid)
            {
                throw new InvalidDataException();
            }
        }
        return UnlockTarget.Observe(saved, intent.Id, expiry, now);
    }, token, write: true);
}
