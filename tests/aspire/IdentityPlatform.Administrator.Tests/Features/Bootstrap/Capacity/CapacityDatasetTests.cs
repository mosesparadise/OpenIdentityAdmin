using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Validate the historical population on a fresh provider lease with the ordinary platform runtime grants.</summary>
[Collection("administrator-bootstrap")]
public sealed class CapacityDatasetTests(BootstrapFixture fixture, ITestOutputHelper output)
{
    private const string Scale = "IDENTITY_CAPACITY_DATASET";
    private const string LargeProfile = "population";
    private const string InvalidScale = "Unsupported capacity dataset.";

    /// <summary>Require deterministic cardinalities and no credentials or role bindings, including after a duplicate seed.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_FreshPlatform_When_LoadingCapacityDataset_Then_ExactHistoricalRowsRemainInert(string provider)
    {
        var count = Environment.GetEnvironmentVariable(Scale) switch
        {
            null => CapacityUsers.Small,
            LargeProfile => CapacityUsers.Population,
            _ => throw new InvalidOperationException(InvalidScale)
        };
        var token = TestContext.Current.CancellationToken;
        await using var lease = await fixture.LeaseAsync(provider);
        await using var scope = lease.Runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CapacityUsers.SeedAsync(database, 0, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CapacityUsers.SeedAsync(database, CapacityUsers.Population + 1, token));
        Assert.False(await database.Users.AnyAsync(token));
        await CapacityUsers.SeedAsync(database, count, token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CapacityUsers.SeedAsync(database, count, token));
        await CapacityUsers.VerifyAsync(lease.Runtime, count, token);
        var applications = count == CapacityUsers.Small ? CapacityApplications.Small : CapacityApplications.Population;
        await CapacityApplications.CheckRollbackAsync(lease.Runtime, token);
        await CapacityApplications.SeedAsync(lease.Runtime, applications, token);
        await CapacityApplications.VerifyAsync(lease.Runtime, applications, token);
        var history = new CapacityHistory(count);
        await history.CheckRollbackAsync(lease.Runtime, token);
        await history.SeedAsync(lease.Runtime, token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => history.SeedAsync(lease.Runtime, token));
        await history.VerifyAsync(lease.Runtime, token);
        Assert.Equal(count, await database.Users.CountAsync(token));
        await CapacityEvidence.RecordAsync(lease, applications, output, token);
    }
}
