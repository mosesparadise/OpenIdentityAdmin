using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts;

/// <summary>Checks the existing native password under account ownership without issuing an Identity cookie.</summary>
internal static class OrdinaryPasswordProof
{
    /// <summary>Requires an account whose native failure counters can be persisted, and charges failed password attempts.</summary>
    internal static async Task<SignInResult> CheckAsync(SignInManager<PlatformUser> signIn, PlatformUser user, string password)
    {
        if (await signIn.UserManager.IsLockedOutAsync(user))
        {
            return SignInResult.NotAllowed;
        }
        foreach (var validator in signIn.UserManager.UserValidators)
        {
            if (!(await validator.ValidateAsync(signIn.UserManager, user)).Succeeded)
            {
                return SignInResult.NotAllowed;
            }
        }
        return await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
    }

    /// <summary>Verifies the credential and native update generation independently after any internal Identity saves.</summary>
    internal static async Task<PlatformUser> RequireSavedAsync(PlatformDbContext database, PlatformUser user, CancellationToken token)
    {
        var saved = await database.Users.AsNoTracking().SingleAsync(row => row.Id == user.Id, token);
        if (saved.Id != user.Id || saved.SecurityStamp != user.SecurityStamp || saved.PasswordHash != user.PasswordHash ||
            saved.ConcurrencyStamp != user.ConcurrencyStamp || saved.Email != user.Email || saved.EmailConfirmed != user.EmailConfirmed)
        {
            throw new InvalidDataException();
        }
        return saved;
    }
}
