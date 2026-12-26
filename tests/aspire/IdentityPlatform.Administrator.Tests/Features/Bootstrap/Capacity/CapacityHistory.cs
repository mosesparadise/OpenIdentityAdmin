using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Load historical metadata only on disposable leases with the reviewed user and application sizes.</summary>
internal sealed class CapacityHistory(int users)
{
    private const string Occupied = "Historical data requires an empty journal and token store.";
    private const int PerApplication = 2, Batch = 200;
    private static readonly DateTime Created = DateTimeOffset.FromUnixTimeSeconds(CapacityJournal.End).UtcDateTime;
    private static readonly DateTime Expired = Created.AddMinutes(1);
    private readonly int applications = users switch
    {
        CapacityUsers.Small => CapacityApplications.Small,
        CapacityUsers.Population => CapacityApplications.Population,
        _ => throw new ArgumentOutOfRangeException(nameof(users))
    };

    /// <summary>Roll back the first combined batch after both tables have accepted writes.</summary>
    internal async Task CheckRollbackAsync(IServiceProvider runtime, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        await InsertTokensAsync(database, 1, token);
        await CapacityJournal.InsertAsync(database, users, applications, 0, 1, token);
        Assert.Equal(PerApplication, await database.Set<OpenIddictEntityFrameworkCoreToken>().CountAsync(token));
        Assert.Equal(1, await database.Set<SecurityAuditIntent>().CountAsync(token));
        await transaction.RollbackAsync(token);
    }

    /// <summary>Commit the tokens and first audit batch together. A failed later batch invalidates the entire lease.</summary>
    internal async Task SeedAsync(IServiceProvider runtime, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var total = applications * CapacityJournal.PerApplication;
        await using (var transaction = await database.Database.BeginTransactionAsync(token))
        {
            if (await database.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(token) ||
                await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(token) ||
                await database.Set<SecurityAuditIntent>().AnyAsync(token))
            {
                throw new InvalidOperationException(Occupied);
            }
            Assert.Equal(users, await database.Users.CountAsync(user => !user.IsEnabled && user.Id.StartsWith(CapacityUsers.Prefix), token));
            await InsertTokensAsync(database, applications, token);
            await CapacityJournal.InsertAsync(database, users, applications, 0, total, token);
            await transaction.CommitAsync(token);
        }
        for (var start = CapacityJournal.Batch; start < total; start += CapacityJournal.Batch)
        {
            await CapacityJournal.InsertAsync(database, users, applications, start, total, token);
        }
    }

    /// <summary>Attach to existing applications and release each batch before loading more native objects.</summary>
    private static async Task InsertTokensAsync(PlatformDbContext database, int count, CancellationToken token)
    {
        var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
        for (var offset = 0; offset < count; offset += Batch)
        {
            var clients = Enumerable.Range(offset + 1, Math.Min(count - offset, Batch)).Select(CapacityApplications.ClientId).ToArray();
            var rows = await database.Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(row => clients.Contains(row.ClientId!) && database.Set<ApplicationPolicy>()
                    .Any(policy => policy.ApplicationId == EF.Functions.Collate(row.Id!, ordinal) && !policy.Enabled && !policy.Retired))
                .ToDictionaryAsync(row => row.ClientId!, token);
            for (var index = 0; index < clients.Length; index++)
            {
                for (var copy = 0; copy < PerApplication; copy++)
                {
                    var subject = (offset + index) * PerApplication + copy + 1;
                    database.Add(new OpenIddictEntityFrameworkCoreToken
                    {
                        Application = rows[clients[index]],
                        Subject = FormattableString.Invariant($"{CapacityUsers.Prefix}{subject}"),
                        Type = OpenIddictConstants.TokenTypeIdentifiers.AccessToken,
                        Status = OpenIddictConstants.Statuses.Revoked,
                        CreationDate = Created,
                        ExpirationDate = Expired
                    });
                }
            }
            Assert.Equal(clients.Length * PerApplication, await database.SaveChangesAsync(token));
            database.ChangeTracker.Clear();
        }
    }

    /// <summary>Count all policy-owned rows, including revoked and expired entries, from a new runtime scope.</summary>
    internal async Task VerifyAsync(IServiceProvider runtime, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var rows = database.Set<OpenIddictEntityFrameworkCoreToken>().AsNoTracking();
        var ordinal = database.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var expected = applications * PerApplication;
        Assert.Equal(expected, await rows.CountAsync(token));
        Assert.False(await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(token));
        Assert.False(await database.Set<AuditDispatch>().AnyAsync(token));
        Assert.False(await rows.AnyAsync(row => row.Type != OpenIddictConstants.TokenTypeIdentifiers.AccessToken ||
            row.Status != OpenIddictConstants.Statuses.Revoked || row.CreationDate != Created || row.ExpirationDate != Expired ||
            row.RedemptionDate != null || row.ReferenceId != null || row.Payload != null || row.Properties != null ||
            row.Authorization != null || row.Subject == null || row.Application == null, token));
        Assert.Equal(expected, await rows.Select(row => row.Subject).Distinct().CountAsync(token));
        Assert.Equal(expected, await rows.CountAsync(row => database.Users.Any(user => !user.IsEnabled && user.Id == EF.Functions.Collate(row.Subject!, ordinal)), token));
        var groups = await rows.GroupBy(row => row.Application!.Id!)
            .Select(group => new { Id = group.Key, Count = group.Count() }).ToDictionaryAsync(group => group.Id, token);
        var policies = await database.Set<ApplicationPolicy>().Where(row => !row.Enabled && !row.Retired).Select(row => row.ApplicationId).ToArrayAsync(token);
        Assert.Equal(applications, policies.Length);
        Assert.Equal(applications, groups.Count);
        Assert.All(policies, id => Assert.Equal(PerApplication, groups[id].Count));
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>();
        var sample = await rows.Select(row => row.Id).FirstAsync(token);
        var native = await manager.FindByIdAsync(sample!, token);
        Assert.NotNull(native);
        Assert.True(await manager.HasStatusAsync(native, OpenIddictConstants.Statuses.Revoked, token));
        Assert.Null(await manager.GetPayloadAsync(native, token));
        Assert.Null(await manager.GetReferenceIdAsync(native, token));
        await CapacityJournal.VerifyAsync(database, users, policies, token);
    }
}
