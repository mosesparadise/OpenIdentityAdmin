using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Seeds existing native Identity accounts, including literal legacy usernames, independently of the management read model.</summary>
internal static class UserDirectoryData
{
    internal const string First = "Dir%Amber";
    internal const string Second = "dIr%Bravo";
    internal const string WildcardDecoy = "DirXBravo";
    internal const string Underscore = "Dir_one";
    internal const string Bracket = "Dir[one]";
    internal const string Accent = "Diré-Aster";
    internal const string Private = "private-directory-canary";
    internal const string ReadGrant = "users.read";
    internal const string BrowserCollection = "/bff/api/v1/users";
    internal const string ApiCollection = "/api/v1/users";

    /// <summary>Saves named targets without administrator enrollment and returns their native opaque IDs for independent row checks.</summary>
    internal static async Task<Dictionary<string, string>> SeedAsync(GovernanceScenario scenario)
    {
        await using var scope = scenario.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var users = new[] { First, Second, WildcardDecoy, Underscore, Bracket, Accent }.Select(name => new PlatformUser
        {
            UserName = name,
            NormalizedUserName = name.ToUpperInvariant(),
            IsEnabled = name != Second,
            Email = Private,
            PasswordHash = Private,
            SecurityStamp = Private,
            PhoneNumber = Private
        }).ToArray();
        database.Users.AddRange(users);
        var token = TestContext.Current.CancellationToken;
        await database.SaveChangesAsync(token);
        var ids = users.Select(user => user.Id).ToArray();
        Assert.False(await database.Set<AdministratorEnrollment>().AnyAsync(row => ids.Contains(row.UserId), token));
        return users.ToDictionary(user => user.UserName!, user => user.Id, StringComparer.Ordinal);
    }

    /// <summary>Sets a native sign-in lock and nonzero counter on the account created by the browser journey.</summary>
    internal static async Task LockAsync(GovernanceScenario scenario, string id)
    {
        const int LockMinutes = 3;
        await using var scope = scenario.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        Assert.True(user.LockoutEnabled);
        user.LockoutEnd = scenario.Journey.Clock.Now.AddMinutes(LockMinutes);
        user.AccessFailedCount = 1;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(token);
    }
}
