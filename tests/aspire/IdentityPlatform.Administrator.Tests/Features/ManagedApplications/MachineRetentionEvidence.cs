using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Reconcile the sole machine on a disposable lease with retained native references and original audit identities.</summary>
internal sealed class MachineRetentionEvidence
{
    private const string Issued = "machine-token-issued";
    private readonly record struct Entry(string Id, string? Properties, DateTime? Expiry);
    private readonly HashSet<Entry> entries = [];
    private readonly HashSet<Guid> audits = [];

    /// <summary>Require immutable prior entries and audit identities across transitions, even after online authority ends.</summary>
    internal async Task RequireAsync(ManagedCacheTestContext test, int issued, bool revoked = false)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rows = await db.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking().Where(row => row.Application!.Id == test.Id)
            .Select(row => new { row.Id, row.Status, row.Type, row.Properties, row.ExpirationDate }).Take(issued + 1).ToArrayAsync(token);
        Assert.Equal(issued, rows.Length);
        foreach (var row in rows)
        {
            Assert.True(row.Type == OpenIddictConstants.TokenTypeIdentifiers.AccessToken && !string.IsNullOrEmpty(row.Id) &&
                !string.IsNullOrEmpty(row.Properties) && row.ExpirationDate.HasValue);
            Assert.True(!revoked || row.Status == OpenIddictConstants.Statuses.Revoked);
            entries.Add(new Entry(row.Id!, row.Properties, row.ExpirationDate));
        }
        var events = await db.Set<SecurityAuditIntent>().Where(row => row.Event == Issued && row.ActorId == test.Id && row.TargetId == test.Id)
            .Select(row => row.Id).Take(issued + 1).ToArrayAsync(token);
        Assert.Equal(issued, events.Length);
        audits.UnionWith(events);
        Assert.Equal(issued, audits.Count);
        Assert.Equal(issued, entries.Count);
        await RequireOccupancyAsync(test, issued, token);
    }

    /// <summary>Read under the issuer governance lock. Roll back its revision change on disposal.</summary>
    private static async Task RequireOccupancyAsync(ManagedCacheTestContext test, int expected, CancellationToken token)
    {
        var factory = test.Http.Environment.IssuerServices.GetRequiredService<IServiceScopeFactory>();
        await using var scope = await ProtocolStorageScope.OpenAsync(factory, token);
        await using var transaction = await ProtocolStorageTransaction.OpenAsync(scope.Owner);
        await ManagedRegistration.LockAsync(scope, token);
        var budget = await ManagedNativeBudget.ReadAsync(scope, test.Http.Now.ToUnixTimeSeconds(), token);
        Assert.Equal(expected, budget.MachineTokens);
    }
}
