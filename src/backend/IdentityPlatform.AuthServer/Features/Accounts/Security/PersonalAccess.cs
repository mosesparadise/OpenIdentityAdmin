using System.Text.Json;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Identity.ProtocolAdmission;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.AuthServer.Features.Accounts.Security;

/// <summary>Describes a managed decision without exposing token, claim or session material.</summary>
internal sealed record PersonalGrant(string Id, string Client, string Scopes, bool Remembered, DateTime CreatedAt);

/// <summary>Lists decisions and withdraws a single selection under issuer session ownership.</summary>
internal sealed record PersonalAccess(string Handle, string Client, long ExpiresAt)
{
    /// <summary>Withdraw a single family or list the earliest live decisions. Untrusted form input never selects a subject.</summary>
    internal static async Task<(PersonalAccess[] Families, PersonalGrant[] Grants)> RunAsync(HttpContext http, JourneySession session, string? handle, string? grant = null)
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
                if (grant is not null)
                {
                    if (await ManagedWithdrawal.EndAsync(scope, session.UserId, grant, null, token))
                    {
                        await RequireSessionAsync(scope, db, session, token);
                        await transaction.CommitAsync(token);
                    }
                    return ([], []);
                }
                if (handle is null)
                {
                    var visible = await scope.Owner.RunAsync(async current => await Visible(db, families)
                        .Take(ManagedLoginRules.AuthorizationLimit).ToArrayAsync(current), token);
                    return (visible, await DecisionsAsync(scope, db, session.UserId, token));
                }
                var family = await scope.Owner.RunAsync(async current => await families.SingleOrDefaultAsync(row => row.SelectorDigest == handle, current), token);
                if (family?.SelectorDigest == handle && family.UserId == session.UserId)
                {
                    await OfflineRevocation.EndAsync(scope, family, OfflineRevocation.Withdrawal, token);
                    await RequireSessionAsync(scope, db, session, token);
                    await transaction.CommitAsync(token);
                }
                return ([], []);
            });
        }
        finally { await request.DrainAsync(); }
    }

    private const string Separator = ", ";

    /// <summary>Offers remembered approvals and active native families separately from the dedicated offline controls.</summary>
    private static ValueTask<PersonalGrant[]> DecisionsAsync(ProtocolStorageScope scope, PlatformDbContext db, string subject,
        CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var now = scope.Owner.Clock.GetUtcNow().UtcDateTime;
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        var rows = await ManagedWithdrawal.Grants(db).Where(row => row.Subject == subject && row.Status == Statuses.Valid &&
            (row.Type == AuthorizationTypes.Permanent || row.Type == AuthorizationTypes.AdHoc &&
            !db.Set<OfflineSession>().Any(value => value.AuthorizationId == (collation == null ? row.Id : EF.Functions.Collate(row.Id!, collation))) &&
            row.Tokens.Any(value => value.Status == Statuses.Valid && value.ExpirationDate > now)))
            .OrderByDescending(row => row.CreationDate).ThenBy(row => row.Id)
            .Select(row => new { row.Id, row.Application!.ClientId, row.Scopes, row.Type, row.CreationDate, row.Subject })
            .Take(ManagedLoginRules.AuthorizationLimit).ToArrayAsync(current);
        return rows.Where(row => row.Subject == subject && row.CreationDate.HasValue).Select(row =>
            new PersonalGrant(row.Id!, row.ClientId!, string.Join(Separator, JsonSerializer.Deserialize<string[]>(row.Scopes!)!),
                row.Type == AuthorizationTypes.Permanent, DateTime.SpecifyKind(row.CreationDate!.Value, DateTimeKind.Utc))).ToArray();
    }, token);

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
