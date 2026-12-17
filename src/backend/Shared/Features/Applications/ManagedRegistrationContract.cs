using IdentityPlatform.Core.Features.Applications;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Applications;

/// <summary>Expose the opt-in Basic web policy without changing existing clients or the required create fields.</summary>
internal static class ManagedRegistrationContract
{
    private const string Field = "requirePar";
    private const string Help = "Require an authenticated push to /connect/par for every sign-in. Only for client_secret_basic web creation. Omission keeps direct authorization.";

    /// <summary>Keep the wire default optional on both management surfaces.</summary>
    internal static void Apply(OpenApiDocument document)
    {
        if (document.Components?.Schemas?.TryGetValue(nameof(ApplicationDetails), out var details) == true &&
            details is OpenApiSchema { Properties: { } projected } shape)
        {
            shape.Required?.Remove(Field);
            ((OpenApiSchema)projected[Field]).Default = null;
        }
        if (document.Components?.Schemas?.TryGetValue(nameof(ApplicationCreate), out var create) == true &&
            create is OpenApiSchema { Properties: { } fields } schema)
        {
            schema.Required?.Remove(Field);
            var option = (OpenApiSchema)fields[Field];
            option.Description = Help;
            option.Default = null;
        }
    }
}
