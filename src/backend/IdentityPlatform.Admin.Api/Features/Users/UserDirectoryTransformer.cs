using IdentityPlatform.Management.Features.Users;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Describes the mapped API directory in the native versioned OpenAPI document.</summary>
internal sealed class UserDirectoryTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Applies the directory contract only when its actual API operation exists.</summary>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        UserDirectoryContract.Apply(document, browser: false);
        return Task.CompletedTask;
    }
}
