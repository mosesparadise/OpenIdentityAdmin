using System.Globalization;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Exercise native client reservations and disabled device policies without retaining usable secrets.</summary>
internal static class CapacityApplications
{
    internal const int Small = 27, Population = 5_000;
    internal const string Prefix = "capacity-device-";
    private static readonly DateTimeOffset Observation = DateTimeOffset.UnixEpoch;

    /// <summary>Keep ordinal catalogue order identical to the numeric order across providers.</summary>
    internal static string ClientId(int index) => FormattableString.Invariant($"{Prefix}{index:D5}");

    /// <summary>Use a dedicated scope so a rejected registration or cancellation cannot leave tracked writes behind.</summary>
    internal static async Task SeedAsync(IServiceProvider runtime, int count, CancellationToken token)
    {
        if (count is not (Small or Population))
        {
            throw new ArgumentOutOfRangeException(nameof(count));
        }
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        await using var transaction = await database.Database.BeginTransactionAsync(token);
        for (var index = 1; index <= count; index++)
        {
            var client = ClientId(index);
            Assert.False(SystemApplication.Reserved(client));
            var native = await manager.CreateAsync(DeviceClientRegistration.Descriptor(client, client), token);
            database.Add(new ApplicationPolicy
            {
                ApplicationId = Assert.IsType<string>(await manager.GetIdAsync(native, token)),
                Profile = ApplicationEditorRules.DeviceProfile,
                Enabled = false,
                Revision = 1,
                ObservedAt = Observation.ToUnixTimeSeconds()
            });
            await database.SaveChangesAsync(token);
            database.ChangeTracker.Clear();
        }
        await transaction.CommitAsync(token);
    }

    /// <summary>Collide at the last client and prove earlier native and policy writes roll back together.</summary>
    internal static async Task CheckRollbackAsync(IServiceProvider runtime, CancellationToken token)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => SeedAsync(runtime, 0, token));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => SeedAsync(runtime, Population + 1, token));
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var last = ClientId(Small);
        var existing = await manager.CreateAsync(DeviceClientRegistration.Descriptor(last, last), token);
        await Assert.ThrowsAsync<OpenIddictExceptions.ValidationException>(() => SeedAsync(runtime, Small, token));
        Assert.Equal(await manager.GetIdAsync(existing, token),
            await database.Set<OpenIddictEntityFrameworkCoreApplication>().Select(row => row.Id).SingleAsync(token));
        Assert.False(await database.Set<ApplicationPolicy>().AnyAsync(token));
        await manager.DeleteAsync(existing, token);
    }

    /// <summary>Match the entire fresh catalogue to the native permissions and policy rows, including the last page.</summary>
    internal static async Task VerifyAsync(IServiceProvider runtime, int count, CancellationToken token)
    {
        await using var scope = runtime.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>();
        var policies = await database.Set<ApplicationPolicy>().AsNoTracking().ToDictionaryAsync(row => row.ApplicationId, token);
        Assert.Equal(count, policies.Count);
        Assert.False(await database.Set<ApplicationBrowserOrigin>().AnyAsync(token));
        Assert.False(await database.Set<ApplicationConsentPolicy>().AnyAsync(token));
        Assert.False(await database.Set<ApplicationOfflinePolicy>().AnyAsync(token));
        Assert.False(await database.Set<AdministratorProtocolProfile>().AnyAsync(token));
        Assert.False(await database.Set<PilotManifest>().AnyAsync(token));
        var clients = new Dictionary<string, string>(StringComparer.Ordinal);
        var rows = database.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().AsAsyncEnumerable();
        await foreach (var row in rows.WithCancellation(token))
        {
            var descriptor = new OpenIddictApplicationDescriptor();
            await manager.PopulateAsync(descriptor, row, token);
            Assert.True(DeviceClientRegistration.Matches(descriptor));
            Assert.Equal(row.ClientId, row.DisplayName);
            Assert.True(descriptor.Permissions.SetEquals(DeviceClientRegistration.Descriptor(row.ClientId!, row.ClientId!).Permissions));
            Assert.True(policies.Remove(row.Id!, out var policy));
            Assert.Equal(ApplicationEditorRules.DeviceProfile, policy.Profile);
            Assert.False(policy.Enabled);
            Assert.False(policy.Retired);
            Assert.Equal(1, policy.Revision);
            Assert.Equal(0, policy.CredentialRevision);
            Assert.Null(policy.CredentialIssuedAt);
            Assert.Null(policy.CredentialExpiresAt);
            Assert.Equal(Observation.ToUnixTimeSeconds(), policy.ObservedAt);
            clients.Add(row.ClientId!, row.Id!);
        }
        Assert.Empty(policies);
        Assert.Equal(count, clients.Count);
        await CheckCatalogueAsync(database, manager, clients, token);
    }

    /// <summary>Traverse the actual list reader and sample management details and exact native lookups at both ends.</summary>
    private static async Task CheckCatalogueAsync(PlatformDbContext database, IOpenIddictApplicationManager manager,
        Dictionary<string, string> clients, CancellationToken token)
    {
        var seen = 0;
        for (var number = 1; seen < clients.Count; number++)
        {
            var query = ApplicationListQuery.Parse([new(ApplicationListQuery.PageParameter, [number.ToString(CultureInfo.InvariantCulture)])]);
            Assert.NotNull(query);
            var page = await ApplicationListReader.ReadAsync(database, query, Observation, token);
            Assert.Equal(Math.Min(ApplicationListQuery.DefaultSize, clients.Count - seen), page.Items.Count);
            foreach (var item in page.Items)
            {
                var client = ClientId(++seen);
                Assert.Equal(client, item.ClientId);
                Assert.Equal(clients[client], item.Id);
            }
            Assert.Equal(seen < clients.Count, page.HasNextPage);
        }
        foreach (var client in new[] { ClientId(1), ClientId(clients.Count) })
        {
            var application = await manager.FindByClientIdAsync(client, token);
            Assert.NotNull(application);
            Assert.Equal(clients[client], await manager.GetIdAsync(application, token));
            var (details, version) = await ApplicationDetailsReader.ReadAsync(database, clients[client], Observation, token);
            Assert.NotNull(version);
            Assert.NotNull(details);
            Assert.Equal(client, details.ClientId);
            Assert.True(details.Editable);
            Assert.False(details.Enabled);
            Assert.Null(details.Credential);
        }
    }
}
