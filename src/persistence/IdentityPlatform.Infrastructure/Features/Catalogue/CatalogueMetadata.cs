using System.Text.Json;
using IdentityPlatform.Core.Features.Catalogue;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Infrastructure.Features.Catalogue;

/// <summary>Use the same finite native projection and resource validation for management reads and health checks.</summary>
internal static class CatalogueMetadata
{
    private const int Probe = 1;
    private const int EmptyObjectProbe = 3;
    private const int ResourceJsonLength = 2048;
    private const int JsonDepth = 2;
    private const string EmptyObject = "{}";

    /// <summary>Bound native fields in the provider query before materializing the descriptor.</summary>
    internal static IQueryable<Row> Project(IQueryable<OpenIddictEntityFrameworkCoreScope> source) =>
        source.Select(row => new Row(
            row.Id!.Substring(0, CatalogueRules.IdentifierLength + Probe),
            row.Name == null ? null : row.Name.Substring(0, CatalogueRules.NameLength + Probe),
            row.DisplayName == null ? null : row.DisplayName.Substring(0, CatalogueRules.DisplayLength + Probe),
            row.Resources == null ? null : row.Resources.Substring(0, ResourceJsonLength + Probe),
            row.Description == null,
            row.Descriptions == null ? null : row.Descriptions.Substring(0, EmptyObjectProbe),
            row.DisplayNames == null ? null : row.DisplayNames.Substring(0, EmptyObjectProbe),
            row.Properties == null ? null : row.Properties.Substring(0, EmptyObjectProbe)));

    /// <summary>Rejects malformed, duplicate or excess native resources before constructing a fixed descriptor with no hidden metadata.</summary>
    internal static OpenIddictScopeDescriptor Descriptor(Row row)
    {
        if (!row.NoDescription || row.Descriptions is not (null or EmptyObject) || row.DisplayNames is not (null or EmptyObject) ||
            row.Properties is not (null or EmptyObject) || row.Resources?.Length > ResourceJsonLength)
        {
            throw new CatalogueRejected(CatalogueFailure.Unsupported);
        }
        var descriptor = new OpenIddictScopeDescriptor { Name = row.Name, DisplayName = row.DisplayName };
        if (row.Resources is null)
        {
            return descriptor;
        }
        using var json = JsonDocument.Parse(row.Resources, new JsonDocumentOptions { MaxDepth = JsonDepth });
        if (json.RootElement.ValueKind != JsonValueKind.Array || json.RootElement.GetArrayLength() > 1)
        {
            throw new CatalogueRejected(CatalogueFailure.Unsupported);
        }
        foreach (var value in json.RootElement.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.String || !CatalogueRules.IsResource(value.GetString()))
            {
                throw new CatalogueRejected(CatalogueFailure.Unsupported);
            }
            descriptor.Resources.Add(value.GetString()!);
        }
        return descriptor;
    }

    /// <summary>Contains only bounded public native metadata and a flag for excluded fields.</summary>
    internal sealed record Row(string Id, string? Name, string? DisplayName, string? Resources, bool NoDescription,
        string? Descriptions, string? DisplayNames, string? Properties);
}
