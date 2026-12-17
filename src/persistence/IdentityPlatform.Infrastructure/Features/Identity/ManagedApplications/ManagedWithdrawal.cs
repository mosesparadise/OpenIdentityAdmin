using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;
using Grant = OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Withdraws one managed decision within the caller's governance, actor and transaction ownership.</summary>
internal static class ManagedWithdrawal
{
    private const string Account = "account", Target = "authorization", Accepted = "accepted";
    private const string Personal = "grant-withdrawn", Prefix = "grant-revoked-";

    /// <summary>Limits personal and operator decisions to registrations owned by this management plane.</summary>
    internal static IQueryable<Grant> Grants(PlatformDbContext db)
    {
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        return db.Set<Grant>().AsNoTracking().Where(row => db.Set<ApplicationPolicy>().Any(policy =>
            policy.ApplicationId == (collation == null ? row.Application!.Id : EF.Functions.Collate(row.Application!.Id!, collation))));
    }

    /// <summary>Rechecks the grant under account ownership and follows only its exact remembered-consent dependencies.</summary>
    internal static async ValueTask<bool> EndAsync(ProtocolStorageScope scope, string actor, string id, string? reason, CancellationToken token)
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        var root = await FindAsync(scope, db, id, token);
        if (root?.Subject is not { } subject || root.Application?.Id is not { } app || reason is null && subject != actor)
        {
            return false;
        }
        if (subject != actor)
        {
            await scope.Owner.RunAsync(async current =>
                await new CeremonyLocks(db).AcquireAsync(new(false, false, [], [subject]), current), token, write: true);
        }
        var current = await FindAsync(scope, db, id, token);
        if (current?.Subject != subject || current.Application?.Id != app || current.Type != root.Type ||
            current.Type is not (AuthorizationTypes.AdHoc or AuthorizationTypes.Permanent))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var children = current.Type == AuthorizationTypes.Permanent ?
            await ChildrenAsync(scope, db, id, subject, app, token) : [];
        var changed = await RevokeAsync(scope, current, actor, token);
        foreach (var child in children)
        {
            var entry = await FindAsync(scope, db, child, token);
            if (entry?.Subject != subject || entry.Application?.Id != app || entry.Type != AuthorizationTypes.AdHoc)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            changed |= await RevokeAsync(scope, entry, actor, token);
        }
        await scope.Owner.RunAsync(ct => VerifyAsync(scope, db, actor, reason, changed, [id, .. children], ct), token, write: true);
        return true;
    }

    /// <summary>Revoke one frozen decision without recursively selecting later consent descendants.</summary>
    internal static async ValueTask EndTargetAsync(ProtocolStorageScope scope, string subject, string actor,
        string id, string app, CancellationToken token)
    {
        var row = await FindAsync(scope, (PlatformDbContext)scope.Owner.Database, id, token);
        if (row?.Subject != subject || row.Application?.Id != app || row.Type is not (AuthorizationTypes.AdHoc or AuthorizationTypes.Permanent))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        await RevokeAsync(scope, row, actor, token);
    }

    /// <summary>Uses the native key and fails closed on database collation aliases.</summary>
    private static ValueTask<Grant?> FindAsync(ProtocolStorageScope scope, PlatformDbContext db, string id, CancellationToken token) =>
        scope.Owner.RunAsync(async current =>
        {
            var row = await Grants(db).Include(value => value.Application).SingleOrDefaultAsync(value => value.Id == id, current);
            return row?.Id == id ? row : null;
        }, token);

    /// <summary>Ignores pending interactions without an issued authorization. Their approval becomes unusable on commit.</summary>
    private static ValueTask<string[]> ChildrenAsync(ProtocolStorageScope scope, PlatformDbContext db, string id, string subject,
        string app, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var links = await db.Set<ManagedLoginInteraction>().AsNoTracking().Where(row => row.ConsentAuthorizationId == id && row.AuthorizationId != null)
            .Select(row => new { row.ApplicationId, row.UserId, row.AuthorizationId, row.ConsentAuthorizationId })
            .Take(ManagedLoginRules.AuthorizationLimit + 1).ToArrayAsync(current);
        if (links.Length > ManagedLoginRules.AuthorizationLimit ||
            links.Any(row => row.ApplicationId != app || row.UserId != subject || row.ConsentAuthorizationId != id))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        return links.Select(row => row.AuthorizationId!).Distinct(StringComparer.Ordinal).ToArray();
    }, token);

    /// <summary>Preserves offline replay evidence and uses native managers for every change to provider-owned state.</summary>
    private static async ValueTask<bool> RevokeAsync(ProtocolStorageScope scope, Grant row, string actor, CancellationToken token)
    {
        var id = row.Id!;
        var family = await scope.Owner.RunAsync(async current => await scope.Owner.Database.Set<OfflineSession>().AsNoTracking()
            .SingleOrDefaultAsync(value => value.AuthorizationId == id, current), token);
        if (family is { Blocked: false })
        {
            if (family.UserId != row.Subject || family.ApplicationId != row.Application!.Id || family.AuthorizationId != id)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            await OfflineRevocation.EndAsync(scope, family, OfflineRevocation.Withdrawal, token, actor);
            return true;
        }
        if (row.Status == Statuses.Revoked && !await scope.Owner.RunAsync(async current =>
            await scope.Owner.Database.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(value => value.Authorization != null &&
                value.Authorization.Id == id && value.Status != Statuses.Revoked, current), token))
        {
            return false;
        }
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var native = await manager.FindByIdAsync(id, token);
        if (native is null || !await ProtocolStorageRows.ReloadAsync(scope, native, token) ||
            await manager.GetIdAsync(native, token) != id || await manager.GetSubjectAsync(native, token) != row.Subject ||
            await manager.GetApplicationIdAsync(native, token) != row.Application!.Id || await manager.GetTypeAsync(native, token) != row.Type ||
            row.Status != Statuses.Revoked && !await manager.TryRevokeAsync(native, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var count = await scope.Services.GetRequiredService<IOpenIddictTokenManager>().RevokeByAuthorizationIdAsync(id, token);
        return row.Status != Statuses.Revoked || count > 0;
    }

    /// <summary>Checks the persisted audit and all affected rows after the last save, before the caller commits.</summary>
    private static async ValueTask VerifyAsync(ProtocolStorageScope scope, PlatformDbContext db, string actor, string? reason,
        bool changed, string[] ids, CancellationToken token)
    {
        if (changed)
        {
            var audit = new SecurityAuditIntent
            {
                Event = reason is null ? Personal : Prefix + reason,
                ActorType = Account,
                ActorId = actor,
                TargetType = Target,
                TargetId = ids[0],
                Outcome = Accepted,
                OccurredAt = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds()
            };
            var expected = FactorBinding.Digest(audit);
            db.Add(audit);
            await db.SaveChangesAsync(token);
            var saved = await db.Set<SecurityAuditIntent>().AsNoTracking().SingleAsync(row => row.Id == audit.Id, token);
            if (expected != FactorBinding.Digest(saved))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
        }
        if (await Grants(db).CountAsync(row => ids.Contains(row.Id!) && row.Status == Statuses.Revoked, token) != ids.Length ||
            await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Authorization != null &&
                ids.Contains(row.Authorization.Id!) && row.Status != Statuses.Revoked, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }
}
