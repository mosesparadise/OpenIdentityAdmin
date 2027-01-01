using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;

/// <summary>Counts actual artifacts for all policy-owned managed applications under common governance serialization.</summary>
internal readonly record struct ManagedNativeBudget(long Tokens, long Authorizations, long Requests, long LiveRequests, long MachineTokens)
{
    // SQL Server pads equality operands even under binary collation. Keep any trailing spaces inside the comparison.
    private const string Boundary = "|";

    /// <summary>Reserves precisely one cached request, never inferring native capacity from interaction rows.</summary>
    internal bool CanCache => Tokens >= 0 && Tokens < ManagedLoginRules.TokenLimit && Authorizations >= 0 &&
        Authorizations <= ManagedLoginRules.AuthorizationLimit && Requests >= 0 && Requests < ManagedLoginRules.RequestLimit &&
        LiveRequests >= 0 && LiveRequests < ManagedLoginRules.LiveLimit;

    /// <summary>Rejects partial or additional native artifacts after the actual cache generator has returned.</summary>
    internal bool MatchesCache(ManagedNativeBudget current) => CanCache && current == (this with
    {
        Tokens = Tokens + 1,
        Requests = Requests + 1,
        LiveRequests = LiveRequests + 1
    });

    /// <summary>Reconcile both retained pools when a non-machine grant adds native tokens or authorizations.</summary>
    internal ManagedNativeBudget WithIssuance(int tokens, int authorizations = 0) => this with
    {
        Tokens = Tokens + tokens,
        Authorizations = Authorizations + authorizations
    };

    /// <summary>Counts every managed token regardless of status, expiry, disablement or retirement under governance ownership.</summary>
    internal static ValueTask<ManagedNativeBudget> ReadAsync(ProtocolStorageScope scope, long expirationCutoff, CancellationToken token) =>
        scope.Owner.RunAsync<ManagedNativeBudget>(async current =>
        {
            var database = scope.Owner.Database;
            var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
            var policies = database.Set<ApplicationPolicy>();
            var authorizations = await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().AsNoTracking()
                .LongCountAsync(row => policies.Any(policy => policy.ApplicationId == EF.Functions.Collate(row.Application!.Id!, ordinal)), current);
            var classified = from row in database.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking()
                             join policy in policies on EF.Functions.Collate(row.Application!.Id!, ordinal) equals policy.ApplicationId
                             select new
                             {
                                 row.Type,
                                 row.Status,
                                 row.ExpirationDate,
                                 Access = row.Type != null && EF.Functions.Collate(row.Type + Boundary, ordinal) == OpenIddictConstants.TokenTypeIdentifiers.AccessToken + Boundary,
                                 Machine = policy.Profile + Boundary == MachineClientRules.Profile + Boundary || policy.Profile + Boundary == MachineClientRules.KeyProfile + Boundary
                             };
            var totals = await classified.GroupBy(_ => 1).Select(group => new
            {
                Total = group.LongCount(),
                Access = group.LongCount(row => row.Access),
                Machine = group.LongCount(row => row.Access && row.Machine)
            }).SingleOrDefaultAsync(current);
            var total = totals?.Total ?? 0;
            var machine = totals?.Machine ?? 0;
            var other = total - machine;
            if (other > ManagedLoginRules.TokenLimit || machine > ManagedLoginRules.MachineTokenLimit)
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            var rows = await classified.Where(row => !row.Access).Select(row => new { row.Type, row.Status, row.ExpirationDate })
                .Take(ManagedLoginRules.TokenLimit + 1).ToArrayAsync(current);
            if (rows.LongLength != total - (totals?.Access ?? 0))
            {
                throw ProtocolStorageOwner.Unavailable();
            }
            var requests = rows.Where(row => string.Equals(row.Type, OpenIddictConstants.TokenTypeIdentifiers.Private.RequestToken,
                StringComparison.OrdinalIgnoreCase)).ToArray();
            var cutoff = DateTimeOffset.FromUnixTimeSeconds(expirationCutoff).UtcDateTime;
            return new(other, authorizations, requests.LongLength, requests.LongCount(row => !Terminal(row.Status) &&
                (row.ExpirationDate is null || row.ExpirationDate >= cutoff)), machine);
        }, token);

    /// <summary>Unknown status remains conservatively live independently of provider collation.</summary>
    private static bool Terminal(string? status) => string.Equals(status, OpenIddictConstants.Statuses.Redeemed, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, OpenIddictConstants.Statuses.Revoked, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, OpenIddictConstants.Statuses.Rejected, StringComparison.OrdinalIgnoreCase);
}
