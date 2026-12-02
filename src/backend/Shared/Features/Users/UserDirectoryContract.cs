using System.Globalization;
using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes the same finite directory page through independently authenticated bearer and browser operations.</summary>
internal static class UserDirectoryContract
{
    private const string BearerScheme = "AdminBearer";
    private const string BrowserScheme = "BrowserSession";
    private const string Permission = "x-required-permission";
    private const string Downstream = "x-downstream-api-version";
    private const int ApiVersion = 1;
    private const string CacheHeader = "Cache-Control";
    private const string NoStore = "no-store";
    private const string SearchDescription = "Literal username prefix using ASP.NET Core Identity normalization.";
    private const string MinimumPage = "1";
    private const string IntegerFormat = "int32";

    /// <summary>Documents only the mapped route and keeps its original authority, cache and pagination requirements explicit.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var route = browser ? UserDirectoryRules.BrowserPath : UserDirectoryRules.ApiPath;
        if (!document.Paths.TryGetValue(route, out var path) || path.Operations?.TryGetValue(HttpMethod.Get, out var operation) != true || operation is null)
        {
            return;
        }
        operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(browser ? BrowserScheme : BearerScheme, document)] = [] }];
        operation.Extensions ??= new Dictionary<string, IOpenApiExtension>();
        operation.Extensions[Permission] = new JsonNodeExtension(JsonValue.Create(UserDirectoryRules.Permission));
        if (browser)
        {
            operation.Extensions[Downstream] = new JsonNodeExtension(JsonValue.Create(ApiVersion));
        }
        operation.Parameters =
        [
            new OpenApiParameter { Name = ApplicationListQuery.SearchParameter, In = ParameterLocation.Query, Description = SearchDescription,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = ApplicationListQuery.MaximumSearch } },
            Number(ApplicationListQuery.PageParameter, ApplicationListQuery.MaximumPage, 1),
            Number(ApplicationListQuery.SizeParameter, ApplicationListQuery.MaximumSize, ApplicationListQuery.DefaultSize)
        ];
        foreach (var response in operation.Responses!.Values.OfType<OpenApiResponse>())
        {
            response.Headers ??= new Dictionary<string, IOpenApiHeader>();
            response.Headers[CacheHeader] = new OpenApiHeader { Required = true, Schema = new OpenApiSchema { Type = JsonSchemaType.String, Const = NoStore } };
        }
        CloseSchema(document, nameof(UserSummary));
        CloseSchema(document, nameof(UserPage));
    }

    /// <summary>Declares the mandatory allowlisted field set for each successful directory response object.</summary>
    private static void CloseSchema(OpenApiDocument document, string name)
    {
        if (document.Components?.Schemas?.TryGetValue(name, out var value) == true && value is OpenApiSchema { Properties: { } fields } schema)
        {
            schema.AdditionalPropertiesAllowed = false;
            schema.Required = fields.Keys.ToHashSet(StringComparer.Ordinal);
        }
    }

    /// <summary>Publishes the canonical positive paging limits and defaults used by the shared management parser.</summary>
    private static OpenApiParameter Number(string name, int maximum, int fallback) => new()
    {
        Name = name,
        In = ParameterLocation.Query,
        Schema = new OpenApiSchema
        {
            Type = JsonSchemaType.Integer,
            Format = IntegerFormat,
            Minimum = MinimumPage,
            Maximum = maximum.ToString(CultureInfo.InvariantCulture),
            Default = JsonValue.Create(fallback)
        }
    };
}
