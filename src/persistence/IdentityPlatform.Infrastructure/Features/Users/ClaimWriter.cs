using System.Security.Claims;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Applies a single allowlisted native claim under the reviewed account version, current catalogue and owned write lease.</summary>
internal static class ClaimWriter
{
    private const string User = "User", Assigned = "UserClaimAssigned";

    /// <summary>Rechecks the protected target and selection, stages one claim with a value-free audit and verifies the resulting projection.</summary>
    internal static ValueTask<ClaimView> StageAsync(ProtocolStorageScope scope, ClaimIntent intent, string actor, Guid correlation,
        DateTimeOffset expiry, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        await UnlockTarget.RequireAsync(db, actor, intent.Id, current);
        using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(db, current);
        var config = scope.Services.GetRequiredService<IConfiguration>();
        var options = ClaimCatalogue.Read(config);
        var user = await manager.FindByIdAsync(intent.Id);
        var before = await ClaimTarget.ObserveAsync(db, user, intent.Id, expiry, options, current);
        RequireAssignment(before, intent);
        var original = db.Entry(user!).CurrentValues.Clone();
        await manager.AssignClaimAsync(user!, new Claim(ClaimCatalogue.NativePrefix + intent.Input.Type, intent.Input.Value));
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        await IdentityChangeAudit.SaveAsync(db, actor, intent.Id, User, Assigned, correlation, now, current);
        var saved = await db.Users.AsNoTracking().SingleAsync(row => row.Id == intent.Id, current);
        RequireUnchangedAccount(db.Entry(saved).CurrentValues, original);
        var after = await ClaimTarget.ObserveAsync(db, saved, intent.Id, expiry, options, current);
        if (after.Version == before.Version || !after.Details.Assignments.SequenceEqual(UserClaimRules.Order(before.Details.Assignments.Append(intent.Input))))
        {
            throw new InvalidDataException();
        }
        ClaimCatalogue.RequireCurrent(config, options);
        return after;
    }, token, write: true);

    /// <summary>Distinguishes a stale review from a fresh unsupported or already-present pair.</summary>
    private static void RequireAssignment(ClaimView view, ClaimIntent intent)
    {
        if (view.Version != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        if (intent.Input is null || !intent.Input.IsValid() || !UserClaimRules.Allows(view.Details.Options, intent.Input))
        {
            throw new UserProfileRejected(UserProfileFailure.Invalid);
        }
        if (view.Details.Assignments.Count >= UserClaimRules.MaximumAssignments || view.Details.Assignments.Contains(intent.Input))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
    }

    /// <summary>Requires a fresh concurrency stamp and exact preservation of every unrelated native scalar including credentials and security stamp.</summary>
    private static void RequireUnchangedAccount(PropertyValues saved, PropertyValues original)
    {
        foreach (var field in original.Properties)
        {
            var same = Equals(saved[field], original[field]);
            if (field.Name == nameof(PlatformUser.ConcurrencyStamp) ? same || string.IsNullOrEmpty(saved[field] as string) : !same)
            {
                throw new InvalidDataException();
            }
        }
    }
}
