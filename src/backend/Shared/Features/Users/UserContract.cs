using System.Text.Json.Nodes;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Publishes the authority and cache boundary shared by account directory and profile operations.</summary>
internal static class UserContract
{
    private const string BearerScheme = "AdminBearer";
    private const string BrowserScheme = "BrowserSession";
    private const string Permission = "x-required-permission";
    private const string Downstream = "x-downstream-api-version";
    private const string CacheHeader = "Cache-Control";
    private const string NoStore = "no-store";

    /// <summary>Marks the actual credential scheme, visibility grant and any explicit request to the versioned downstream API.</summary>
    internal static void Describe(OpenApiDocument document, OpenApiOperation operation, string permission, bool browser, bool local = false)
    {
        operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(browser ? BrowserScheme : BearerScheme, document)] = [] }];
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions[Permission] = new JsonNodeExtension(JsonValue.Create(permission));
        if (browser && !local)
        {
            operation.Extensions[Downstream] = new JsonNodeExtension(JsonValue.Create(1));
        }
        foreach (var response in operation.Responses!.Values.OfType<OpenApiResponse>())
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers[CacheHeader] = new OpenApiHeader { Required = true, Schema = new OpenApiSchema { Type = JsonSchemaType.String, Const = NoStore } };
        }
    }

    /// <summary>Requires every allowlisted JSON property, including explicitly nullable fields, and rejects extra keys.</summary>
    internal static void CloseSchema(OpenApiDocument document, string name)
    {
        if (document.Components?.Schemas?.TryGetValue(name, out var value) == true && value is OpenApiSchema { Properties: { } fields } schema)
        {
            schema.AdditionalPropertiesAllowed = false;
            schema.Required = fields.Keys.ToHashSet(StringComparer.Ordinal);
        }
    }
}
