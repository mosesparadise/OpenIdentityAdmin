using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;

namespace IdentityPlatform.Admin.Api.Features.Authentication;

/// <summary>Reads bounded Identity directory projections under the original bearer authority.</summary>
internal static class ApiDirectoryRead
{
    /// <summary>Keeps the live account, token, grant and page projection within the existing rollback-only API read transaction.</summary>
    internal static Task<T> ReadAsync<T>(IServiceScopeFactory factory, ApiIdentity identity, ApplicationListQuery query,
        ApiResourceProfile profile, TimeProvider clock, ApiReadResource resource,
        Func<PlatformDbContext, ILookupNormalizer, ApplicationListQuery, DateTimeOffset, CancellationToken, Task<T>> projection, CancellationToken token) =>
        ProjectAsync(factory, identity, profile, clock, resource, (services, database, expiry, current) =>
            projection(database, services.GetRequiredService<ILookupNormalizer>(), query, expiry, current), token);

    /// <summary>Projects one authorized resource with the original identity, current profile and earliest source deadline.</summary>
    internal static Task<T> ProjectAsync<T>(IServiceScopeFactory factory, ApiIdentity identity, ApiResourceProfile profile,
        TimeProvider clock, ApiReadResource resource, Func<IServiceProvider, PlatformDbContext, DateTimeOffset, CancellationToken, Task<T>> projection, CancellationToken token) =>
        ProjectWithGrantsAsync(factory, identity, profile, clock, resource,
            (services, db, expiry, _, current) => projection(services, db, expiry, current), token);

    /// <summary>Derive UI capabilities from the same live snapshot as the authorized read. Each subsequent request checks authority anew.</summary>
    internal static async Task<T> ProjectWithGrantsAsync<T>(IServiceScopeFactory factory, ApiIdentity identity, ApiResourceProfile profile,
        TimeProvider clock, ApiReadResource resource, Func<IServiceProvider, PlatformDbContext, DateTimeOffset, IReadOnlySet<string>, CancellationToken, Task<T>> projection, CancellationToken token)
    {
        await using var scope = factory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<PlatformDbContext>();
        await using var transaction = await CeremonyTransaction.OpenApiReadAsync(database, services.GetRequiredService<NativeOperation>(), identity.Subject, token);
        await services.GetRequiredService<ProtocolStorageSelection>().SelectApiReadAsync(transaction, database, identity.Subject);
        var access = await ApiCurrentAccess.ReadAsync(services, database, transaction, identity, profile.Callback, clock, resource);
        if (access.Status != StatusCodes.Status200OK)
        {
            throw new ApplicationHttpRejected(access.Status);
        }
        var expiry = await ApiCurrentAccess.ExpiryAsync(services, identity, access.SourceExpiry, clock, transaction.Token);
        var page = await projection(services, database, expiry, access.Grants, transaction.Token);
        transaction.RequireApiRead(database, identity.Subject);
        return page;
    }
}
