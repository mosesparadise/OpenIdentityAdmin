using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Timestamp only the matching durable withdrawal event in the owning API or issuer transaction.</summary>
internal sealed class CapacityCommit : DbTransactionInterceptor
{
    internal const string Revocation = "managed-access-client-revoked", Disable = "ApplicationDisabled";
    private readonly ConcurrentDictionary<(string Target, string Event), long> timestamps = new();

    /// <summary>Observe the existing store without changing its authentication, transaction or request pipeline.</summary>
    internal void Register(IServiceCollection services) =>
        services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(this));

    /// <summary>Record one monotonic observation per synthetic authority transition and reject duplicates.</summary>
    public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        var timestamp = Stopwatch.GetTimestamp();
        if (eventData.Context is PlatformDbContext database)
        {
            foreach (var row in database.ChangeTracker.Entries<SecurityAuditIntent>())
            {
                if (row.Entity.Event is Revocation or Disable or GovernedRoleEvidence.Removed && row.Entity.TargetId is { } target)
                {
                    Assert.True(timestamps.TryAdd((target, row.Entity.Event), timestamp));
                }
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>Fail if a no-op, rollback or unrelated commit would otherwise satisfy a successful HTTP result.</summary>
    internal long Take(string target, string action)
    {
        Assert.True(timestamps.TryRemove((target, action), out var value));
        return value;
    }
}
