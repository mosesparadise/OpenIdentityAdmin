using System.Runtime.CompilerServices;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Bounded, inert Identity rows on a test lease. These accounts have no proof of possession.</summary>
internal static class CapacityUsers
{
    internal const int Small = 257, Population = 100_000;
    internal const string Prefix = "capacity-user-";
    private const string Occupied = "Synthetic user range already occupied.";
    private const string Normalized = "CAPACITY-USER-";
    private const int Batch = 5_000;

    private const string Insert = """
        INSERT INTO platform."AspNetUsers" ("Id","UserName","NormalizedUserName","SecurityStamp","ConcurrencyStamp",
            "IsEnabled","LockoutEnabled","AccessFailedCount","EmailConfirmed","PhoneNumberConfirmed","TwoFactorEnabled")
        SELECT CONCAT({0},n), CONCAT({0},n), CONCAT({1},n),
            CONCAT('inert-security-',n), CONCAT('inert-concurrency-',n),
            {2}, {3}, 0, {2}, {2}, {2}
        """;
    private const string PostgreSql = " FROM generate_series({4},{5}) AS series(n)";
    private const string SqlServer = " FROM (SELECT value AS n FROM GENERATE_SERIES({4},{5})) series";

    /// <summary>Reject unreviewed sizes before any write and roll back all batches on failure.</summary>
    internal static async Task SeedAsync(PlatformDbContext database, int count, CancellationToken token)
    {
        if (count is not (Small or Population))
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        if (await database.Users.AnyAsync(user => user.Id.StartsWith(Prefix), token))
        {
            throw new InvalidOperationException(Occupied);
        }
        for (var start = 1; start <= count; start += Batch)
        {
            var end = Math.Min(count, start + Batch - 1);
            var statement = FormattableStringFactory.Create(Insert + (database.Database.IsNpgsql() ? PostgreSql : SqlServer),
                Prefix, Normalized, false, true, start, end);
            var written = await database.Database.ExecuteSqlAsync(statement, token);
            Assert.Equal(end - start + 1, written);
        }
        await transaction.CommitAsync(token);
    }

    /// <summary>Re-read the entire committed range and resolve representative names through Identity.</summary>
    internal static async Task VerifyAsync(IServiceProvider runtime, int count, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var users = database.Users.AsNoTracking().Where(user => user.Id.StartsWith(Prefix));
        Assert.Equal(count, await users.CountAsync(token));
        Assert.Equal(count, await users.Select(user => user.NormalizedUserName).Distinct().CountAsync(token));
        Assert.Equal(count, await users.Select(user => user.SecurityStamp).Distinct().CountAsync(token));
        Assert.Equal(count, await users.Select(user => user.ConcurrencyStamp).Distinct().CountAsync(token));
        Assert.False(await users.AnyAsync(user => user.UserName == null || user.NormalizedUserName == null ||
            user.Id != user.UserName ||
            user.IsEnabled || !user.LockoutEnabled || user.AccessFailedCount != 0 || user.LockoutEnd != null ||
            user.PasswordHash != null || user.SecurityStamp == null || user.ConcurrencyStamp == null ||
            user.Email != null || user.NormalizedEmail != null || user.PhoneNumber != null ||
            user.EmailConfirmed || user.PhoneNumberConfirmed || user.TwoFactorEnabled, token));
        Assert.False(await database.UserRoles.AnyAsync(row => row.UserId.StartsWith(Prefix), token));
        Assert.False(await database.UserClaims.AnyAsync(row => row.UserId.StartsWith(Prefix), token));
        Assert.False(await database.UserLogins.AnyAsync(row => row.UserId.StartsWith(Prefix), token));
        Assert.False(await database.UserTokens.AnyAsync(row => row.UserId.StartsWith(Prefix), token));
        Assert.False(await database.UserPasskeys.AnyAsync(row => row.UserId.StartsWith(Prefix), token));
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var names = users.Select(user => new { user.UserName, user.NormalizedUserName }).AsAsyncEnumerable();
        await foreach (var row in names.WithCancellation(token))
        {
            Assert.Equal(manager.NormalizeName(row.UserName), row.NormalizedUserName);
        }
        foreach (var index in new[] { 1, Math.Min(count, Batch), Math.Min(count, Batch + 1), count }.Distinct())
        {
            var name = FormattableString.Invariant($"{Prefix}{index}");
            var user = await manager.FindByNameAsync(name);
            Assert.NotNull(user);
            Assert.Equal(name, user.Id);
            Assert.False(await manager.HasPasswordAsync(user));
        }
    }
}
