using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Revokes only live entries with the exact human subject, including tokens without an authorization.</summary>
internal static class DisablementGrants
{
    private const int BatchSize = 16;

    /// <summary>Drains eligible native entries in bounded batches within the original transaction and deadline.</summary>
    internal static async Task RevokeAsync(ProtocolStorageScope scope, string subject, CancellationToken token)
    {
        var db = scope.Owner.Database;
        await scope.Owner.RunAsync(current => new ValueTask(ConsentSuspension.RevokeAsync(db, subject, current)), token, write: true);
        await DrainAsync(scope, Authorizations(db, subject), subject, AuthorizationAsync, token);
        await DrainAsync(scope, Tokens(db, subject), subject, TokenAsync, token);
    }

    /// <summary>Reconciles the final persisted state after the audit save using exact subject comparisons.</summary>
    internal static async Task RequireRevokedAsync(DbContext db, string subject, CancellationToken token)
    {
        await ConsentSuspension.RequireCurrentAsync(db, subject, token);
        if (await Authorizations(db, subject).AsAsyncEnumerable().AnyAsync(row => row.Subject == subject, token) ||
            await Tokens(db, subject).AsAsyncEnumerable().AnyAsync(row => row.Subject == subject, token))
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Selects live authorization candidates using the indexed native subject column.</summary>
    private static IQueryable<Candidate> Authorizations(DbContext db, string subject) => db.Set<OpenIddictEntityFrameworkCoreAuthorization>().AsNoTracking()
            .Where(row => row.Subject == subject && row.Status == Statuses.Valid).Select(row => new Candidate(row.Id!, row.Subject!));

    /// <summary>Selects valid and inactive token candidates, including entries without a linked authorization.</summary>
    private static IQueryable<Candidate> Tokens(DbContext db, string subject) => db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking()
            .Where(row => row.Subject == subject && (row.Status == Statuses.Valid || row.Status == Statuses.Inactive))
            .Select(row => new Candidate(row.Id!, row.Subject!));

    /// <summary>Applies ordinal matching after the indexed provider predicate and releases the reader before invoking native managers.</summary>
    private static async Task DrainAsync(ProtocolStorageScope scope, IQueryable<Candidate> query, string subject,
        Func<ProtocolStorageScope, string, string, CancellationToken, Task> revoke, CancellationToken token)
    {
        while (true)
        {
            var ids = await scope.Owner.RunAsync(async current => await query.AsAsyncEnumerable()
                .Where(row => row.Subject == subject).Select(row => row.Id).Take(BatchSize).ToArrayAsync(current), token);
            if (ids.Length == 0)
            {
                return;
            }
            foreach (var id in ids)
            {
                await revoke(scope, subject, id, token);
            }
        }
    }

    /// <summary>Requires a current, exactly owned authorization and verifies the persisted revocation.</summary>
    private static async Task AuthorizationAsync(ProtocolStorageScope scope, string subject, string id, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var row = await manager.FindByIdAsync(id, token);
        if (row is null || !await ProtocolStorageRows.ReloadAsync(scope, row, token) || await manager.GetIdAsync(row, token) != id ||
            await manager.GetSubjectAsync(row, token) != subject || await manager.GetStatusAsync(row, token) != Statuses.Valid ||
            !await manager.TryRevokeAsync(row, token) || !await ProtocolStorageRows.ReloadAsync(scope, row, token) ||
            await manager.GetStatusAsync(row, token) != Statuses.Revoked)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Preserves redeemed, rejected and already revoked token evidence.</summary>
    private static async Task TokenAsync(ProtocolStorageScope scope, string subject, string id, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var row = await manager.FindByIdAsync(id, token);
        if (row is null || !await ProtocolStorageRows.ReloadAsync(scope, row, token) || await manager.GetIdAsync(row, token) != id ||
            await manager.GetSubjectAsync(row, token) != subject || await manager.GetStatusAsync(row, token) is not (Statuses.Valid or Statuses.Inactive) ||
            !await manager.TryRevokeAsync(row, token) || !await ProtocolStorageRows.ReloadAsync(scope, row, token) ||
            await manager.GetStatusAsync(row, token) != Statuses.Revoked)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    private sealed record Candidate(string Id, string Subject);
}
