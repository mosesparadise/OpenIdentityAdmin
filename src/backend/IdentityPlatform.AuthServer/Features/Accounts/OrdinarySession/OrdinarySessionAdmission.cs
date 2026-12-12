using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Protocol.Policy;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;

/// <summary>Checks ordinary account eligibility at the native password and authenticated read boundaries.</summary>
internal static class OrdinarySessionAdmission
{
    /// <summary>Checks the exact normalized native account, including lockout accounting, before creating any session.</summary>
    internal static async Task<Admission> StartAsync(ProtocolStorageScope scope, PlatformDbContext db, string username, string password,
        string? previousHandle, CancellationToken token)
    {
        var normalized = scope.Services.GetRequiredService<ILookupNormalizer>().NormalizeName(username);
        var user = await db.Users.SingleOrDefaultAsync(row => row.NormalizedUserName == normalized, token);
        if (user is null || user.NormalizedUserName != normalized || !await EligibleAsync(scope, db, user, token) ||
            !await PilotAccountLock.AcquireAsync(db, user.Id, user.SecurityStamp, token))
        {
            return new(null, true);
        }
        using var active = scope.Services.GetRequiredService<NativeOperation>().Enter(token);
        var manager = scope.Services.GetRequiredService<SignInManager<PlatformUser>>();
        var material = user.TwoFactorEnabled ? await scope.Services.GetRequiredService<OrdinaryVault>().ReadAsync(db, user.Id, token) : null;
        using var selection = material is null ? null : scope.Services.GetRequiredService<FactorAccess>().SelectOrdinary(material, token);
        var result = await OrdinaryPasswordProof.CheckAsync(manager, user, password);
        if (!result.Succeeded)
        {
            return new(null, result.IsNotAllowed);
        }
        var saved = await OrdinaryPasswordProof.RequireSavedAsync(db, user, token);
        if (saved.NormalizedUserName != normalized || !await EligibleAsync(scope, db, saved, token))
        {
            throw new InvalidDataException();
        }
        if (saved.TwoFactorEnabled)
        {
            var challenge = await scope.Services.GetRequiredService<FactorTickets>().BeginAsync(db, saved,
                material ?? throw new FactorUnavailableException(), token);
            return new(null, false, challenge);
        }
        var receipt = await OrdinarySessionLedger.StartAsync(db, saved, previousHandle, scope.Owner.Clock, token);
        if (receipt is not null && receipt != await ReadAsync(scope, db, receipt.Id, token))
        {
            throw new InvalidDataException();
        }
        return new(receipt, false);
    }

    /// <summary>Returns the current username only for a live session of the unchanged exact ordinary subject.</summary>
    internal static async Task<OrdinarySessionReceipt?> ReadAsync(ProtocolStorageScope scope, PlatformDbContext db, string handle,
        CancellationToken token)
    {
        var row = await OrdinarySessionLedger.FindAsync(db, handle, scope.Owner.Clock, token);
        if (row is null)
        {
            return null;
        }
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == row.UserId, token);
        if (user is null || user.Id != row.UserId || !await EligibleAsync(scope, db, user, token))
        {
            return null;
        }
        var factor = user.TwoFactorEnabled ? await scope.Services.GetRequiredService<OrdinaryVault>().ReadAsync(db, user.Id, token) : null;
        return row.SecurityStamp == OrdinarySessionLedger.Binding(user, factor)
            ? new(row.Id, user.UserName!, row.AuthenticatedAt, row.ExpiresAt, user.TwoFactorEnabled) : null;
    }

    /// <summary>Reconciles native enablement, credential generation, lockout, second factor and account-purpose restrictions.</summary>
    internal static async Task<bool> EligibleAsync(ProtocolStorageScope scope, PlatformDbContext db, PlatformUser user, CancellationToken token)
    {
        if (!user.IsEnabled || !user.LockoutEnabled || string.IsNullOrEmpty(user.PasswordHash) ||
            string.IsNullOrEmpty(user.UserName) || user.UserName.Length > UserDirectoryRules.UserNameLength || string.IsNullOrEmpty(user.SecurityStamp) ||
            user.LockoutEnd >= scope.Owner.Clock.GetUtcNow() || user.TwoFactorEnabled != await OrdinaryVault.ExistsAsync(db, user.Id, token) || await ClosedAccountSubject.ExistsAsync(db, user.Id, token))
        {
            return false;
        }
        try
        {
            await DeletionTarget.RequireUnprotectedAsync(db, string.Empty, user.Id, token);
            return true;
        }
        catch (UserProfileRejected) { return false; }
    }

    /// <summary>Separates network-visible denial from the need for dummy password work after releasing database locks.</summary>
    internal sealed record Admission(OrdinarySessionReceipt? Session, bool Dummy, string? Challenge = null);
}
