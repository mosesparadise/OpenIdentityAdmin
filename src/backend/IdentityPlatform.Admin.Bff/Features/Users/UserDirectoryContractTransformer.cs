using IdentityPlatform.Management.Features.Users;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Describes mapped cookie-authenticated directory and profile operations in the versioned browser contract.</summary>
internal sealed class UserDirectoryContractTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Applies directory and profile contracts to the host’s mapped browser operations.</summary>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        UserDirectoryContract.Apply(document, browser: true);
        UserProfileContract.Apply(document, browser: true);
        return Task.CompletedTask;
    }
}
