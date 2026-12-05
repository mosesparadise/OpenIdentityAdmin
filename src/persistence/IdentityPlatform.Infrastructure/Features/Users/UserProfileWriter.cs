using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Changes only the two editable Identity fields and their native derivative stamps in the calling transaction.</summary>
internal static class UserProfileWriter
{
    private const string User = "User", Created = "UserCreated", Updated = "UserProfileUpdated";

    /// <summary>Stages the native change and audit once on the same owned connection and verifies both before releasing the write lease.</summary>
    internal static ValueTask<UserProfileView> StageAsync(ProtocolStorageScope scope, UserProfileIntent intent, string actor, Guid correlation,
        DateTimeOffset deadline, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var database = (PlatformDbContext)scope.Owner.Database;
        using var operation = scope.Services.GetRequiredService<NativeOperation>().Enter(current);
        var manager = scope.Services.GetRequiredService<UserProfileManager>();
        manager.RequireContext(database, current);
        var user = await LoadAsync(database, manager, actor, intent, current);
        var original = database.Entry(user).CurrentValues.Clone();
        var creating = intent.Id is null;
        var confirmed = !creating && user.Email == intent.Input.Email && user.EmailConfirmed;
        user.UserName = intent.Input.UserName;
        user.Email = intent.Input.Email;
        user.EmailConfirmed = confirmed;
        var result = creating ? await manager.CreateAsync(user) : await manager.UpdateSecurityStampAsync(user);
        RequireSuccess(result, manager.ErrorDescriber);
        var id = (string)original[nameof(PlatformUser.Id)]!;
        await IdentityChangeAudit.SaveAsync(database, actor, id, User, creating ? Created : Updated, correlation, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds(), current);
        var saved = await database.Users.AsNoTracking().SingleAsync(row => row.Id == id, current);
        Verify(database, manager, original, saved, intent, confirmed);
        return await UserProfileTarget.ReadAsync(database, actor, id, deadline, current);
    }, token, write: true);

    /// <summary>Creates a fresh credentialless row or compares the current subject-bound stamp before changing an ordinary subject.</summary>
    private static async Task<PlatformUser> LoadAsync(PlatformDbContext database, UserProfileManager manager, string actor, UserProfileIntent intent, CancellationToken token)
    {
        if (!UserProfileRules.IsValid(intent.Input))
        {
            throw new UserProfileRejected(UserProfileFailure.Invalid);
        }
        if (intent.Id is null)
        {
            return new PlatformUser();
        }
        var user = await manager.FindByIdAsync(intent.Id);
        if (user is null || user.Id != intent.Id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        await UserProfileTarget.RequireOrdinaryAsync(database, actor, user.Id, token);
        if (UserProfileVersion.Create(user.Id, user.ConcurrencyStamp) != intent.Version)
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        if (user.UserName == intent.Input.UserName && user.Email == intent.Input.Email)
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        return user;
    }

    /// <summary>Compares independent persisted fields to the frozen original and explicitly allowed native changes.</summary>
    private static void Verify(PlatformDbContext database, UserProfileManager manager, PropertyValues original, PlatformUser saved, UserProfileIntent intent, bool confirmed)
    {
        var creating = intent.Id is null;
        if (saved.UserName != intent.Input.UserName || saved.Email != intent.Input.Email || saved.EmailConfirmed != confirmed ||
            saved.NormalizedUserName != manager.NormalizeName(intent.Input.UserName) || saved.NormalizedEmail != manager.NormalizeEmail(intent.Input.Email) ||
            string.IsNullOrEmpty(saved.SecurityStamp) || string.IsNullOrEmpty(saved.ConcurrencyStamp) ||
            !creating && (saved.SecurityStamp == original[nameof(saved.SecurityStamp)] as string ||
                saved.ConcurrencyStamp == original[nameof(saved.ConcurrencyStamp)] as string))
        {
            throw new InvalidDataException();
        }
        var persisted = database.Entry(saved).CurrentValues;
        foreach (var property in original.Properties)
        {
            if (property.Name is nameof(saved.UserName) or nameof(saved.NormalizedUserName) or nameof(saved.Email) or nameof(saved.NormalizedEmail) or
                nameof(saved.EmailConfirmed) or nameof(saved.SecurityStamp) or nameof(saved.ConcurrencyStamp))
            {
                continue;
            }
            var expected = creating && property.Name == nameof(saved.LockoutEnabled) ? manager.Options.Lockout.AllowedForNewUsers : original[property];
            if (!Equals(expected, persisted[property]))
            {
                throw new InvalidDataException();
            }
        }
    }

    /// <summary>Maps known native validation and optimistic-concurrency failures without copying their messages into public responses.</summary>
    internal static void RequireSuccess(IdentityResult result, IdentityErrorDescriber errors, UserProfileFailure invalid = UserProfileFailure.Invalid)
    {
        if (result.Succeeded)
        {
            return;
        }
        var codes = result.Errors.Select(error => error.Code).ToHashSet(StringComparer.Ordinal);
        if (codes.Contains(errors.ConcurrencyFailure().Code))
        {
            throw new UserProfileRejected(UserProfileFailure.Stale);
        }
        if (codes.Contains(errors.DuplicateUserName(string.Empty).Code))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        if (codes.Contains(errors.InvalidUserName(string.Empty).Code) || codes.Contains(errors.InvalidEmail(string.Empty).Code))
        {
            throw new UserProfileRejected(invalid);
        }
        throw new InvalidDataException();
    }
}

/// <summary>Binds the actor's original authority to the immutable create or full profile replacement and its native precondition.</summary>
internal sealed record UserProfileIntent(string? Id, UserProfileInput Input, string? Version);
