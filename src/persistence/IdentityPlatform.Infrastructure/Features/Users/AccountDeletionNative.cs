using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Scrubs finite native batches without changing historical redeemed outcomes or crossing subject ownership.</summary>
internal static class AccountDeletionNative
{
    internal const int BatchSize = 64;
    private const string Sentinel = "|";

    /// <summary>Clears tokens before authorizations so anonymous descendants and request references remain discoverable until scrubbed.</summary>
    internal static async Task<bool> RunAsync(ProtocolStorageScope scope, string subject, CancellationToken token)
    {
        var ids = await scope.Owner.RunAsync(async current => await Tokens(scope.Owner.Database, subject)
            .OrderBy(row => row.Id).Select(row => row.Id!).Take(BatchSize).ToArrayAsync(current), token);
        foreach (var id in ids)
        {
            await TokenAsync(scope, subject, id, token);
        }
        if (ids.Length != 0)
        {
            return true;
        }
        ids = await scope.Owner.RunAsync(async current => await Authorizations(scope.Owner.Database, subject)
            .OrderBy(row => row.Id).Select(row => row.Id!).Take(BatchSize).ToArrayAsync(current), token);
        foreach (var id in ids)
        {
            await AuthorizationAsync(scope, subject, id, token);
        }
        return ids.Length != 0;
    }

    /// <summary>Finds all personal native token material, including inactive, unlinked and subjectless request descendants.</summary>
    private static IQueryable<OpenIddictEntityFrameworkCoreToken> Tokens(DbContext db, string subject)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var exact = subject + Sentinel;
        return db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row =>
            ((row.Subject == subject && EF.Functions.Collate(row.Subject + Sentinel, ordinal) == exact) ||
            (row.Authorization!.Subject == subject && EF.Functions.Collate(row.Authorization.Subject + Sentinel, ordinal) == exact) ||
            db.Set<LoginInteraction>().Any(item => item.CompletedUserId == subject && item.RequestTokenId == EF.Functions.Collate(row.Id!, ordinal) && EF.Functions.Collate(item.CompletedUserId + Sentinel, ordinal) == exact &&
                EF.Functions.Collate(item.RequestTokenId + Sentinel, ordinal) == row.Id + Sentinel) ||
            db.Set<ManagedLoginInteraction>().Any(item => item.UserId == subject && EF.Functions.Collate(item.UserId + Sentinel, ordinal) == exact &&
                (EF.Functions.Collate(item.RequestId + Sentinel, ordinal) == row.Id + Sentinel ||
                EF.Functions.Collate(item.DeviceEntryId + Sentinel, ordinal) == row.Id + Sentinel || EF.Functions.Collate(item.CodeId + Sentinel, ordinal) == row.Id + Sentinel)) ||
            db.Set<IssuerContinuation>().Any(item => item.UserId == subject && EF.Functions.Collate(item.UserId + Sentinel, ordinal) == exact &&
                EF.Functions.Collate(item.RequestId + Sentinel, ordinal) == row.Id + Sentinel)) &&
            (row.Status == Statuses.Valid || row.Status == Statuses.Inactive || row.Payload != null || row.Properties != null || row.ReferenceId != null));
    }

    /// <summary>Removes retained consent properties and scope material while preserving the opaque native lineage and terminal state.</summary>
    private static IQueryable<OpenIddictEntityFrameworkCoreAuthorization> Authorizations(DbContext db, string subject)
    {
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        return db.Set<OpenIddictEntityFrameworkCoreAuthorization>().Where(row => row.Subject == subject && EF.Functions.Collate(row.Subject + Sentinel, ordinal) == subject + Sentinel &&
            (row.Status == Statuses.Valid || row.Status == Statuses.Inactive || row.Properties != null || row.Scopes != null));
    }

    /// <summary>Uses the native manager so its validation, concurrency and cache semantics remain in force.</summary>
    private static async Task TokenAsync(ProtocolStorageScope scope, string subject, string id, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictTokenManager>();
        var row = await manager.FindByIdAsync(id, token) as OpenIddictEntityFrameworkCoreToken;
        if (row is null || !await ProtocolStorageRows.ReloadAsync(scope, row, token) || row.Id != id)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        if (row.Subject is not null && row.Subject != subject)
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        var status = row.Status is Statuses.Valid or Statuses.Inactive ? Statuses.Revoked : row.Status;
        var originalSubject = row.Subject;
        row.Status = status;
        row.Payload = null;
        row.Properties = null;
        row.ReferenceId = null;
        await manager.UpdateAsync(row, token);
        if (!await ProtocolStorageRows.ReloadAsync(scope, row, token) || row.Id != id || row.Subject != originalSubject ||
            row.Status != status || row.Payload is not null || row.Properties is not null || row.ReferenceId is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Preserves historical authorization outcomes and removes all consent properties through the native manager.</summary>
    private static async Task AuthorizationAsync(ProtocolStorageScope scope, string subject, string id, CancellationToken token)
    {
        var manager = scope.Services.GetRequiredService<IOpenIddictAuthorizationManager>();
        var row = await manager.FindByIdAsync(id, token) as OpenIddictEntityFrameworkCoreAuthorization;
        if (row is null || !await ProtocolStorageRows.ReloadAsync(scope, row, token) || row.Id != id || row.Subject != subject)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
        var status = row.Status is Statuses.Valid or Statuses.Inactive ? Statuses.Revoked : row.Status;
        row.Status = status;
        row.Properties = null;
        row.Scopes = null;
        await manager.UpdateAsync(row, token);
        if (!await ProtocolStorageRows.ReloadAsync(scope, row, token) || row.Id != id || row.Subject != subject ||
            row.Status != status || row.Properties is not null || row.Scopes is not null)
        {
            throw ProtocolStorageOwner.Unavailable();
        }
    }

    /// <summary>Requires a fresh empty work set after the completion audit, rejecting mutation by save callbacks.</summary>
    internal static async Task<bool> HasWorkAsync(DbContext db, string subject, CancellationToken token) =>
        await Tokens(db, subject).AnyAsync(token) || await Authorizations(db, subject).AnyAsync(token);
}
