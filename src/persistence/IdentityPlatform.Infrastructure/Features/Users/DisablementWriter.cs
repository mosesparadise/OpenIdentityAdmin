using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Disables an ordinary Identity account and revokes its local authority in one owned transaction.</summary>
internal static class DisablementWriter
{
    private const int SessionBatchSize = 64;
    private const string User = "User", SecurityEvent = "UserDisabledForSecurity", OffboardingEvent = "UserDisabledForOffboarding";

    /// <summary>Locks issuance before reading the target and publishes a verified result only after native revocation and audit.</summary>
    internal static async ValueTask<DisablementView> StageAsync(ProtocolStorageScope scope, DisablementIntent intent, string actor,
        Guid correlation, DateTimeOffset deadline, CancellationToken token)
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var original = await scope.Owner.RunAsync(async current =>
        {
            await PilotProtocolGate.AcquireAsync(db, current);
            var before = await DisablementTarget.ReadAsync(db, actor, intent.Id, deadline, current);
            if (!intent.Input.IsValid() || before.Version != intent.Version)
            {
                throw new UserProfileRejected(intent.Input.IsValid() ? UserProfileFailure.Stale : UserProfileFailure.Invalid);
            }
            if (!before.Details.Enabled)
            {
                throw new UserProfileRejected(UserProfileFailure.Conflict);
            }
            using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
            var manager = scope.Services.GetRequiredService<UserProfileManager>();
            manager.RequireContext(db, current);
            var user = await manager.FindByIdAsync(intent.Id);
            if (user is null || user.Id != intent.Id)
            {
                throw new UserProfileRejected(UserProfileFailure.Missing);
            }
            var fields = db.Entry(user).CurrentValues.Clone();
            await manager.DisableAsync(user);
            await RevokeSessionsAsync(db, intent.Id, current);
            return fields;
        }, token, write: true);
        await DisablementGrants.RevokeAsync(scope, intent.Id, token);
        return await FinishAsync(scope, intent, actor, correlation, deadline, original, token);
    }

    /// <summary>Checks every persisted Identity scalar after the reason-coded audit save.</summary>
    private static ValueTask<DisablementView> FinishAsync(ProtocolStorageScope scope, DisablementIntent intent, string actor,
        Guid correlation, DateTimeOffset deadline, PropertyValues original, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var action = intent.Input.Reason == DisableUser.Security ? SecurityEvent : OffboardingEvent;
        await IdentityChangeAudit.SaveAsync(db, actor, intent.Id, User, action, correlation, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), current);
        var saved = await db.Users.AsNoTracking().SingleAsync(row => row.Id == intent.Id, current);
        var values = db.Entry(saved).CurrentValues;
        foreach (var field in original.Properties)
        {
            var valid = field.Name switch
            {
                nameof(saved.IsEnabled) => !saved.IsEnabled,
                nameof(saved.SecurityStamp) or nameof(saved.ConcurrencyStamp) => values[field] is string { Length: > 0 } && !Equals(original[field], values[field]),
                _ => Equals(original[field], values[field])
            };
            if (!valid)
            {
                throw new InvalidDataException();
            }
        }
        await DisablementGrants.RequireRevokedAsync(db, intent.Id, current);
        if (await db.Set<LocalIdentitySession>().Where(row => row.UserId == intent.Id && !row.Revoked).Select(row => row.UserId)
            .AsAsyncEnumerable().AnyAsync(subject => subject == intent.Id, current))
        {
            throw new InvalidDataException();
        }
        return await DisablementTarget.ReadAsync(db, actor, intent.Id, deadline, current);
    }, token, write: true);

    /// <summary>Checks provider matches for exact ownership before updating session state under the issuance fence.</summary>
    private static async Task RevokeSessionsAsync(PlatformDbContext db, string subject, CancellationToken token)
    {
        var sessions = db.Set<LocalIdentitySession>().Where(row => row.UserId == subject && !row.Revoked);
        while (true)
        {
            var ids = await sessions.AsNoTracking().Select(row => new { row.Id, row.UserId }).AsAsyncEnumerable()
                .Where(row => row.UserId == subject).Select(row => row.Id).Take(SessionBatchSize).ToArrayAsync(token);
            if (ids.Length == 0)
            {
                return;
            }
            var changed = await sessions.Where(row => ids.Contains(row.Id)).ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true), token);
            if (changed != ids.Length)
            {
                throw new InvalidDataException();
            }
        }
    }
}
