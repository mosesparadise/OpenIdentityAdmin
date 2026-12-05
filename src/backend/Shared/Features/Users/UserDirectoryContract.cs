using System.Globalization;
using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes the same finite directory page through independently authenticated bearer and browser operations.</summary>
internal static class UserDirectoryContract
{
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
        UserContract.Describe(document, operation, UserDirectoryRules.Permission, browser);
        operation.Parameters =
        [
            new OpenApiParameter { Name = ApplicationListQuery.SearchParameter, In = ParameterLocation.Query, Description = SearchDescription,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = ApplicationListQuery.MaximumSearch } },
            Number(ApplicationListQuery.PageParameter, ApplicationListQuery.MaximumPage, 1),
            Number(ApplicationListQuery.SizeParameter, ApplicationListQuery.MaximumSize, ApplicationListQuery.DefaultSize)
        ];
        UserContract.CloseSchema(document, nameof(UserSummary));
        UserContract.CloseSchema(document, nameof(UserPage));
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
