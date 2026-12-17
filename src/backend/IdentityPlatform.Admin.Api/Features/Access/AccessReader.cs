using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Admin.Api.Features.Access;

/// <summary>Projects only public metadata. Ordering keys stay in SQL and never enter the continuation.</summary>
internal static class AccessReader
{
    private const string Administrator = "administrator", Ordinary = "ordinary", Expired = "expired", Open = "open", Ended = "ended";

    /// <summary>Pages over native or local records with a fixed descending creation order and stable internal tie break.</summary>
    internal static async Task<AccessPage> ReadAsync(PlatformDbContext db, string route, AccessQuery query, DateTimeOffset now,
        DateTimeOffset expiry, CancellationToken token)
    {
        var rows = route == AccessRoutes.Sessions ? await SessionsAsync(db, query, now.ToUnixTimeSeconds(), token) :
            await NativeAsync(db, route, query, token);
        var items = rows.Take(query.Size).ToArray();
        string? next = null;
        if (rows.Length > items.Length)
        {
            var boundary = items[^1].CreatedAt.UtcDateTime;
            var offset = items.Count(item => item.CreatedAt.UtcDateTime == boundary) + (query.Boundary == boundary ? query.Skip : 0);
            next = FormattableString.Invariant($"{boundary.Ticks}.{offset}");
        }
        return new(items, query.Size, next, expiry);
    }

    /// <summary>Restricts both projections to managed registrations, including retained history for retired clients.</summary>
    private static async Task<AccessEntry[]> NativeAsync(PlatformDbContext db, string route, AccessQuery q, CancellationToken token)
    {
        var collation = db.GetDatabaseProvider().Model.IdentityOrdinalCollation;
        var source = route == AccessRoutes.Grants ?
            ManagedWithdrawal.Grants(db).Select(row => new
            {
                row.Id,
                row.Subject,
                row.Application!.ClientId,
                row.Status,
                row.Type,
                row.CreationDate,
                ExpirationDate = (DateTime?)null
            }) :
            db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking().Where(row => db.Set<ApplicationPolicy>().Any(policy =>
                policy.ApplicationId == (collation == null ? row.Application!.Id : EF.Functions.Collate(row.Application!.Id!, collation))))
                .Select(row => new { row.Id, row.Subject, row.Application!.ClientId, row.Status, row.Type, row.CreationDate, row.ExpirationDate });
        var page = await source.Where(row => row.CreationDate != null &&
            (q.Subject == null || (collation == null ? row.Subject : EF.Functions.Collate(row.Subject!, collation)) == q.Subject) &&
            (q.Client == null || (collation == null ? row.ClientId : EF.Functions.Collate(row.ClientId!, collation)) == q.Client) &&
            (q.Status == null || (collation == null ? row.Status : EF.Functions.Collate(row.Status!, collation)) == q.Status) &&
            (q.From == null || row.CreationDate >= q.From && row.CreationDate < q.Until) &&
            (q.Boundary == null || row.CreationDate <= q.Boundary))
            .OrderByDescending(row => row.CreationDate).ThenBy(row => row.Id).Skip(q.Skip).Take(q.Size + 1)
            .Select(row => new
            {
                Grant = route == AccessRoutes.Grants ? row.Id : null,
                row.Subject,
                row.ClientId,
                row.Type,
                row.Status,
                row.CreationDate,
                row.ExpirationDate
            }).ToArrayAsync(token);
        return page.Select(row => new AccessEntry(row.Grant, row.Subject, row.ClientId, row.Type!, row.Status!,
            Utc(row.CreationDate!.Value), row.ExpirationDate is { } end ? Utc(end) : null)).ToArray();
    }

    /// <summary>Computes the earlier idle or absolute limit without asserting account eligibility or disclosing session keys.</summary>
    private static async Task<AccessEntry[]> SessionsAsync(PlatformDbContext db, AccessQuery q, long now, CancellationToken token)
    {
        var from = Seconds(q.From);
        var until = Seconds(q.Until);
        var boundary = Seconds(q.Boundary);
        var admins = db.Set<AdministratorSession>().AsNoTracking().Select(row => new
        {
            row.UserId,
            Start = row.CreatedAt,
            End = row.LastActivityAt + AdministratorPolicy.IdleSeconds < row.ExpiresAt ?
                row.LastActivityAt + AdministratorPolicy.IdleSeconds : row.ExpiresAt,
            row.Revoked,
            Closed = false,
            AdminId = (Guid?)row.Id,
            LocalId = (string?)null
        });
        var ordinary = db.Set<LocalIdentitySession>().AsNoTracking().Select(row => new
        {
            row.UserId,
            Start = row.AuthenticatedAt,
            End = row.EndedAt ?? row.ExpiresAt,
            row.Revoked,
            Closed = row.EndedAt != null,
            AdminId = (Guid?)null,
            LocalId = (string?)row.Id
        });
        var page = await admins.Concat(ordinary).Where(row => (q.Subject == null || row.UserId == q.Subject) &&
            (from == null || row.Start >= from && row.Start < until) && (boundary == null || row.Start <= boundary))
            .Select(row => new
            {
                row.UserId,
                row.Start,
                row.End,
                row.AdminId,
                row.LocalId,
                Status = row.Revoked ? AccessRoutes.Revoked : row.Closed ? Ended : row.End <= now ? Expired : Open
            })
            .Where(row => q.Status == null || row.Status == q.Status)
            .OrderByDescending(row => row.Start).ThenBy(row => row.AdminId).ThenBy(row => row.LocalId)
            .Skip(q.Skip).Take(q.Size + 1).Select(row => new { row.UserId, row.Start, row.End, row.Status, Admin = row.AdminId != null })
            .ToArrayAsync(token);
        return page.Select(row => new AccessEntry(null, row.UserId, null, row.Admin ? Administrator : Ordinary, row.Status,
            DateTimeOffset.FromUnixTimeSeconds(row.Start), DateTimeOffset.FromUnixTimeSeconds(row.End))).ToArray();
    }

    /// <summary>Restores the native UTC convention even for providers returning unspecified DateTime values.</summary>
    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    /// <summary>Converts optional UTC predicates outside the provider expression.</summary>
    private static long? Seconds(DateTime? time) => time.HasValue ? Utc(time.Value).ToUnixTimeSeconds() : null;
}
