using System.Text.Json;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Catalogue;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Resolve distinct page assignments in bounded sets. Only exact, enabled and fully validated dependencies are eligible.</summary>
internal static class EligibleScopes
{
    /// <summary>Use native scope names and resources as the sole assignment source. Exclude protected system identities even after a rename.</summary>
    internal static async Task<Dictionary<string, string>> ReadAsync(PlatformDbContext db, RegistrationCheck[] checks, CancellationToken token)
    {
        var names = checks.SelectMany(check => check.Scopes).Distinct(StringComparer.Ordinal).ToArray();
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (names.Length == 0)
        {
            return result;
        }
        var ordinal = db.GetDatabaseProvider().Model.SessionOrdinalCollation;
        var query = db.Set<OpenIddictEntityFrameworkCoreScope>().AsNoTracking().Where(row => names.Contains(row.Name!) &&
            !db.Set<PilotManifest>().Any(pilot =>
                EF.Functions.Collate(pilot.ScopeId, ordinal) == EF.Functions.Collate(row.Id!, ordinal)) &&
            !db.Set<AdministratorProtocolProfile>().Any(admin =>
                EF.Functions.Collate(admin.ScopeId, ordinal) == EF.Functions.Collate(row.Id!, ordinal)));
        var rows = await CatalogueMetadata.Project(query).Take(names.Length + 1).ToArrayAsync(token);
        if (rows.Length > names.Length)
        {
            throw new InvalidDataException();
        }
        var descriptors = Parse(rows);
        var ids = descriptors.Keys.ToArray();
        var resources = descriptors.Values.SelectMany(value => value.Resources).Distinct(StringComparer.Ordinal).ToArray();
        var policies = await db.Set<ScopePolicy>().AsNoTracking().Where(row => ids.Contains(row.ScopeId))
            .ToDictionaryAsync(row => row.ScopeId, StringComparer.Ordinal, token);
        var audiences = await db.Set<ApiAudience>().AsNoTracking().Where(row => resources.Contains(row.Resource))
            .ToDictionaryAsync(row => row.Resource, StringComparer.Ordinal, token);
        foreach (var (id, descriptor) in descriptors)
        {
            var scope = Resolve(id, descriptor, policies.GetValueOrDefault(id), audiences);
            if (scope is { Enabled: true })
            {
                result.Add(scope.Name, scope.Kind);
            }
        }
        return result;
    }

    /// <summary>A malformed catalogue resource invalidates its own assignments. Provider failures still abort the entire page.</summary>
    private static Dictionary<string, OpenIddictScopeDescriptor> Parse(CatalogueMetadata.Row[] rows)
    {
        var descriptors = new Dictionary<string, OpenIddictScopeDescriptor>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            try
            {
                descriptors.Add(row.Id, CatalogueMetadata.Descriptor(row));
            }
            catch (Exception error) when (error is CatalogueRejected or JsonException)
            {
                continue;
            }
        }
        return descriptors;
    }

    /// <summary>Reject policy drift and disabled or aliased audiences before applying the shared catalogue validation.</summary>
    private static CatalogueScope? Resolve(string id, OpenIddictScopeDescriptor descriptor, ScopePolicy? policy,
        Dictionary<string, ApiAudience> audiences)
    {
        try
        {
            var resource = descriptor.Resources.SingleOrDefault();
            var audience = resource is null ? null : audiences.GetValueOrDefault(resource);
            if (resource is not null && audience is not { Enabled: true })
            {
                return null;
            }
            return CatalogueScope.Capture(id, descriptor, policy, audience is null ? null : CatalogueAudience.Capture(audience));
        }
        catch (CatalogueRejected)
        {
            return null;
        }
    }
}
