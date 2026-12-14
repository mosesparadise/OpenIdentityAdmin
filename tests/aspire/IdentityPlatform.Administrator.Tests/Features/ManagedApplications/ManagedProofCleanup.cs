using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Runs the real issuer maintenance pass between protocol operations and observes the exact bound proof independently.</summary>
internal static class ManagedProofCleanup
{
    /// <summary>Checks persisted proof survival or reclamation without relying on the total number of unrelated rows cleaned up.</summary>
    internal static async Task RequireAsync(ManagedCacheTestContext test, Guid? id, bool retained = true)
    {
        Assert.NotNull(id);
        var token = TestContext.Current.CancellationToken;
        await using (var issuer = test.Http.Environment.IssuerServices.CreateAsyncScope())
        {
            await issuer.ServiceProvider.GetRequiredService<CeremonyCleanup>().RunAsync(token);
        }
        await using var observer = test.Http.Scope();
        var database = observer.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(retained, await database.Set<AdministratorInteraction>().AnyAsync(row => row.Id == id, token));
    }
}
