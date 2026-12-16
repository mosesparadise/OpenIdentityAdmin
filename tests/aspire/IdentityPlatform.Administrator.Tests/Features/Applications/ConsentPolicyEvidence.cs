using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Checks the exact product decision independently of the native client descriptor and issuer.</summary>
internal static class ConsentPolicyEvidence
{
    private const string Explicit = "explicit", Disabled = "disabled";

    /// <summary>Loads a single independent initial decision with exact application identity on either provider.</summary>
    internal static async Task RequireAsync(PlatformDbContext database, string id, CancellationToken token)
    {
        var policy = await database.Set<ApplicationConsentPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token);
        Assert.Equal(id, policy.ApplicationId);
        Assert.Equal(Explicit, policy.Mode);
        Assert.Equal(1, policy.Revision);
        var offline = await database.Set<ApplicationOfflinePolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token);
        Assert.Equal(id, offline.ApplicationId);
        Assert.Equal(Disabled, offline.Mode);
        Assert.Equal(1, offline.Revision);
    }

    /// <summary>Removes only the explicit decision in disposable storage and proves the operation cannot silently repair it.</summary>
    internal static async Task WithoutAsync(ApplicationHttpFixture test, string id, Func<Task> operation)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await RequireAsync(database, id, token);
        var policies = database.Set<ApplicationConsentPolicy>().Where(row => row.ApplicationId == id);
        var policy = await policies.AsNoTracking().SingleAsync(token);
        Assert.Equal(1, await policies.ExecuteDeleteAsync(token));
        try
        {
            await operation();
            Assert.False(await policies.AnyAsync(token));
        }
        finally
        {
            database.Add(policy);
            Assert.Equal(1, await database.SaveChangesAsync(token));
        }
    }
}
