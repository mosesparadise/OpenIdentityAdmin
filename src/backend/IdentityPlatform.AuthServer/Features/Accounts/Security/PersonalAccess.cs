using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.AuthServer.Features.Accounts.Security;

/// <summary>Shows just this authenticated administrator's offline families. Each withdrawal rechecks identity under the issuer locks.</summary>
internal sealed record PersonalAccess(string Handle, string Client, long ExpiresAt)
{
    /// <summary>Withdraw a single family or list the earliest live decisions. Untrusted form input never selects a subject.</summary>
    internal static async Task<PersonalAccess[]> RunAsync(HttpContext http, JourneySession session, string? handle)
    {
        var request = new ProtocolStorageRequest(http.RequestServices.GetRequiredService<TimeProvider>(), http.RequestAborted);
        try
        {
            return await request.RunAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), async (scope, token) =>
            {
                scope.Services.GetRequiredService<ProtocolStorageSelection>().Select(ProtocolStorageMode.Owned);
                await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
                await ProtocolAdmissionOwnership.AcquireAsync(scope.Owner, session.UserId, token);
                var db = (PlatformDbContext)scope.Owner.Database;
                await RequireSessionAsync(scope, db, session, token);
                var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
                var families = db.Set<OfflineSession>().AsNoTracking().Where(row => row.UserId == session.UserId &&
                    !row.Blocked && row.AuthorizationId != null && row.ExpiresAt > now);
                if (handle is null)
                {
                    return await scope.Owner.RunAsync(async current => await Visible(db, families)
                        .Take(ManagedLoginRules.AuthorizationLimit).ToArrayAsync(current), token);
                }
                var family = await scope.Owner.RunAsync(async current => await families.SingleOrDefaultAsync(row => row.SelectorDigest == handle, current), token);
                if (family?.SelectorDigest == handle && family.UserId == session.UserId)
                {
                    await OfflineRevocation.EndAsync(scope, family, OfflineRevocation.Withdrawal, token);
                    await RequireSessionAsync(scope, db, session, token);
                    await transaction.CommitAsync(token);
                }
                return Array.Empty<PersonalAccess>();
            });
        }
        finally { await request.DrainAsync(); }
    }

    /// <summary>Compare native identifiers with the same ordinal semantics as the independent family records.</summary>
    private static IQueryable<PersonalAccess> Visible(PlatformDbContext db, IQueryable<OfflineSession> families)
    {
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        return from row in families
               join grant in db.Set<OpenIddictEntityFrameworkCoreAuthorization>() on row.AuthorizationId equals
                   (collation == null ? grant.Id : EF.Functions.Collate(grant.Id!, collation))
               where grant.Status == OpenIddict.Abstractions.OpenIddictConstants.Statuses.Valid &&
                   row.UserId == (collation == null ? grant.Subject : EF.Functions.Collate(grant.Subject!, collation)) &&
                   row.ApplicationId == (collation == null ? grant.Application!.Id : EF.Functions.Collate(grant.Application!.Id!, collation))
               orderby row.ExpiresAt, row.SelectorDigest
               select new PersonalAccess(row.SelectorDigest, grant.Application!.ClientId!, row.ExpiresAt);
    }

    /// <summary>Check the named administrator session and all current account bindings independently of browser claims.</summary>
    private static ValueTask RequireSessionAsync(ProtocolStorageScope scope, PlatformDbContext db, JourneySession session, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var id = session.UserId;
            var user = await db.Users.AsNoTracking().SingleAsync(row => row.Id == id, current);
            var enrollment = await db.Set<AdministratorEnrollment>().AsNoTracking().SingleAsync(row => row.UserId == id, current);
            var authentication = await db.Set<AdministratorAuthentication>().AsNoTracking().SingleAsync(row => row.UserId == id, current);
            var stored = await db.Set<AdministratorSession>().AsNoTracking().SingleAsync(row => row.PublicId == session.SessionId, current);
            if (stored.PublicId != session.SessionId || stored.UserId != id || user.Id != id || enrollment.UserId != id ||
                authentication.UserId != id || !JourneySessionState.Allows(user, enrollment, authentication, stored, scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds()))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }, token);
}
