using IdentityPlatform.Management.Features.Users;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace IdentityPlatform.Admin.Bff.Features.Users;

/// <summary>Describes the mapped cookie-authenticated directory in the existing versioned browser contract.</summary>
internal sealed class UserDirectoryContractTransformer : IOpenApiDocumentTransformer
{
    /// <summary>Applies the shared page and query constraints when the current host offers the directory endpoint.</summary>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        UserDirectoryContract.Apply(document, browser: true);
        return Task.CompletedTask;
    }
}
