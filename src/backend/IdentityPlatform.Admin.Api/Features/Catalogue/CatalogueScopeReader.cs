using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Admin.Api.Features.Catalogue;

/// <summary>Reads finite native scope metadata through the selected rollback-only store without materializing arbitrary native properties.</summary>
internal static class CatalogueScopeReader
{
    /// <summary>Protects persisted system IDs and requires exact native/policy/resource identity before sharing the pure catalogue validator.</summary>
    internal static async Task<CatalogueScope> ReadAsync(IServiceProvider services, PlatformDbContext database, string id, CancellationToken token)
    {
        if (await database.Set<AdministratorProtocolProfile>().AsNoTracking().AnyAsync(row => row.ScopeId == id, token) ||
            await database.Set<PilotManifest>().AsNoTracking().AnyAsync(row => row.ScopeId == id, token))
        {
            throw new CatalogueRejected(CatalogueFailure.Unsupported);
        }
        var row = await NativeAsync(services, id, token);
        if (row is null || row.Id != id)
        {
            throw new CatalogueRejected(CatalogueFailure.Missing);
        }
        var descriptor = CatalogueMetadata.Descriptor(row);
        var policy = await database.Set<ScopePolicy>().AsNoTracking().SingleOrDefaultAsync(value => value.ScopeId == id, token);
        var resource = descriptor.Resources.SingleOrDefault();
        var audience = resource is null ? null : await database.Set<ApiAudience>().AsNoTracking().SingleOrDefaultAsync(value => value.Resource == resource, token);
        if (resource is not null && (audience is null || audience.Resource != resource))
        {
            throw new CatalogueRejected(CatalogueFailure.Unsupported);
        }
        return CatalogueScope.Capture(id, descriptor, policy, audience is null ? null : CatalogueAudience.Capture(audience));
    }

    /// <summary>Bounds every projected native string in SQL and tests excluded metadata without retrieving its contents.</summary>
    private static async Task<CatalogueMetadata.Row?> NativeAsync(IServiceProvider services, string id, CancellationToken token)
    {
        var store = services.GetRequiredService<IOpenIddictScopeStore<OpenIddictEntityFrameworkCoreScope>>();
        var rows = store.ListAsync((source, key) => CatalogueMetadata.Project(source.Where(row => row.Id == key)), id, token);
        CatalogueMetadata.Row? result = null;
        await foreach (var row in rows.WithCancellation(token))
        {
            if (result is not null)
            {
                throw new InvalidDataException();
            }
            result = row;
        }
        return result;
    }
}
