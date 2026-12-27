using System.Net;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using static IdentityPlatform.Administrator.Tests.Features.ManagedApplications.ManagedOfflineTests;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Require replay containment to follow the original family across real issuer and database contention.</summary>
internal static class CapacityRefresh
{
    private const string Replay = "managed-offline-replayed", Renewed = "managed-offline-renewed";

    /// <summary>Warm both roots with the original bearer, then prove an independent consent can still rotate after replay.</summary>
    internal static async Task<(int, int, int)> CheckAsync(ManagedCacheTestContext test, CapacityCatalogue catalogue, HttpClient peer, CancellationToken token)
    {
        await ReviewAsync(test);
        var target = await IssueAsync(test);
        var original = await FamilyAsync(test, token);
        Assert.False(original.Blocked);
        Assert.NotNull(original.AuthorizationId);
        var other = await IssueAsync(test);
        await ActiveAsync(test, peer, target);
        await ActiveAsync(test, test.Http.IssuerClient, target);
        var issued = 0;
        var unavailable = 0;
        var reads = await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            var responses = await CapacityRace.CompeteAsync(test, () => target.Flow.RefreshAsync(target.Refresh),
                () => target.Flow.RefreshAsync(target.Refresh, client: peer));
            using var primary = responses[0];
            using var secondary = responses[1];
            var published = await CapacityRace.ResultAsync(responses);
            issued = published is null ? 0 : 1;
            unavailable = responses.Count(result => result.StatusCode == HttpStatusCode.ServiceUnavailable);
            await RequireReplayAsync(test, target);
            using var replay = await target.Flow.RefreshAsync(target.Refresh, client: peer);
            await ManagedTokenEvidence.ErrorAsync(replay, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
            using var denied = await ManagedConsentTest.ReadAsync(test, target.Access, client: peer);
            await ManagedConsentTest.DeniedAsync(denied);
            if (published is not null)
            {
                var next = await ReadAsync(target.Flow, published, Request);
                Assert.True(next.Refresh != target.Refresh && next.Access != target.Access);
                await RequireRevocationAsync(test, next);
            }
            await VerifyAsync(test, original, published is not null, token);
        }, token);
        var survivor = await RenewAsync(other);
        await ActiveAsync(test, peer, survivor);
        await ActiveAsync(test, test.Http.IssuerClient, survivor);
        return (reads, issued, unavailable);
    }

    /// <summary>Capture the original family before adding a separate positive control.</summary>
    private static async Task<OfflineSession> FamilyAsync(ManagedCacheTestContext test, CancellationToken token)
    {
        await using var scope = test.Http.Scope();
        return await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Set<OfflineSession>().AsNoTracking().SingleAsync(token);
    }

    /// <summary>Demand the exact signed-in subject without email disclosure from each independent issuer.</summary>
    private static async Task ActiveAsync(ManagedCacheTestContext test, HttpClient issuer, Credentials credentials)
    {
        using var profile = await ManagedConsentTest.ReadAsync(test, credentials.Access, client: issuer);
        await ManagedConsentTest.RequireAsync(profile, test.Http.Environment.Issuer.Account.ActorId, null, false);
    }

    /// <summary>Bind the one replay event and every rotation to the original family, deadline and native authorization.</summary>
    private static async Task VerifyAsync(ManagedCacheTestContext test, OfflineSession original, bool published, CancellationToken token)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var blocked = await db.Set<OfflineSession>().AsNoTracking().SingleAsync(family => family.Blocked, token);
        Assert.True(blocked.CorrelationId == original.CorrelationId && blocked.AuthorizationId == original.AuthorizationId);
        Assert.Equal(original.ExpiresAt, blocked.ExpiresAt);
        Assert.True(blocked.ExpiresAt > test.Http.Now.ToUnixTimeSeconds());
        var events = db.Set<SecurityAuditIntent>().Where(row => row.RelatedCorrelationId == original.CorrelationId &&
            row.TargetId == original.ApplicationId && row.ActorId == original.UserId);
        Assert.Equal(1, await events.CountAsync(row => row.Event == Replay, token));
        var rotations = await events.CountAsync(row => row.Event == Renewed, token);
        Assert.InRange(rotations, published ? 1 : 0, 1);
        var tokens = (await test.SnapshotAsync()).Tokens.Where(row => row.Authorization?.Id == original.AuthorizationId);
        Assert.Equal(1 + rotations, tokens.Count(row => row.Type == OpenIddictConstants.TokenTypeIdentifiers.RefreshToken));
    }
}
