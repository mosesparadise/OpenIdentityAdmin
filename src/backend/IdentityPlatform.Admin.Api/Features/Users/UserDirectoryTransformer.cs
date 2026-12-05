using IdentityPlatform.Management.Features.Users;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Describes mapped directory and profile operations in the native versioned API document.</summary>
internal sealed class UserDirectoryTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Applies directory and profile contracts to the host’s mapped account operations.</summary>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        UserDirectoryContract.Apply(document, browser: false);
        UserProfileContract.Apply(document, browser: false);
        return Task.CompletedTask;
    }
}
