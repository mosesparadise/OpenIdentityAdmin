using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.KeyInventory;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Apply one read-only public inventory contract to both native document surfaces.</summary>
internal static class InventoryContract
{
    private const string Description = "One designated issuer instance. UTC epoch seconds except expiresAt. Expiring means at most 30 days remain. Configured roles do not assert current validity.";
    private const string Items = "items", Purpose = "purpose", Role = "role", Validity = "validity";
    private const string Certificate = "certificateSha256", Key = "keySha256", Digest = "^[0-9A-F]{64}$";
    private const int Minimum = 3;

    /// <summary>Bind the read grant, close all reachable models and publish only the finite field vocabulary.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var path = browser ? Inventory.BrowserPath : Inventory.ApiPath;
        if (!document.Paths.TryGetValue(path, out var item) || item.Operations is null || !item.Operations.TryGetValue(HttpMethod.Get, out var read) || read is null)
        {
            return;
        }
        UserContract.Describe(document, read, Inventory.Permission, browser);
        read.Description = Description;
        foreach (var name in new[] { nameof(InventoryReport), nameof(InventoryEntry), nameof(CertificateInfo) })
        {
            UserContract.CloseSchema(document, name);
            var fields = ((OpenApiSchema)document.Components!.Schemas![name]).Properties!;
            foreach (var field in fields.Values.OfType<OpenApiSchema>().Where(field => field.Type?.HasFlag(JsonSchemaType.Integer) == true))
            {
                field.Type = JsonSchemaType.Integer;
                field.Pattern = null;
            }
            if (name == nameof(CertificateInfo))
            {
                fields[Purpose] = Choices(Inventory.Signing, Inventory.Encryption, Inventory.Wrapping);
                fields[Role] = Choices(Inventory.Active, Inventory.Staged, Inventory.Retiring);
                fields[Certificate] = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = Digest };
                fields[Key] = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = Digest };
            }
            else if (name == nameof(InventoryEntry))
            {
                fields[Validity] = Choices(InventoryValidity.Pending, InventoryValidity.Valid, InventoryValidity.Warning, InventoryValidity.Expired);
            }
            else
            {
                var array = (OpenApiSchema)fields[Items];
                array.MinItems = Minimum;
                array.MaxItems = Inventory.Maximum;
            }
        }
    }

    /// <summary>Require exact casing on every enumerated value.</summary>
    private static OpenApiSchema Choices(params string[] values) => new()
    {
        Type = JsonSchemaType.String,
        Enum = values.Select(value => (JsonNode)JsonValue.Create(value)!).ToList()
    };
}
