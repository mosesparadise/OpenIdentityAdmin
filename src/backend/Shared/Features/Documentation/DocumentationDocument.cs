using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Applications;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Documentation;

/// <summary>Generates the host's native versioned OpenAPI 3.1 contract without exposing an unfiltered HTTP route.</summary>
internal static class DocumentationDocument
{
    internal const string ExpiryHeader = "X-Documentation-Expires";
    private const string Format = "json";

    /// <summary>Resolves only the caller's fixed document name and bounds native serialization before parsing the projection source.</summary>
    internal static async Task<JsonObject> GenerateAsync(IServiceProvider services, string name, CancellationToken token)
    {
        var provider = services.GetRequiredKeyedService<IOpenApiDocumentProvider>(name);
        var document = await provider.GetOpenApiDocumentAsync(token);
        using var buffer = new MemoryStream();
        await document.SerializeAsync(buffer, OpenApiSpecVersion.OpenApi3_1, Format, token);
        if (buffer.Length > ApplicationProjection.MaximumResponseBytes)
        {
            throw new InvalidDataException();
        }
        buffer.Position = 0;
        return (await JsonNode.ParseAsync(buffer, cancellationToken: token))?.AsObject() ?? throw new InvalidDataException();
    }
}
