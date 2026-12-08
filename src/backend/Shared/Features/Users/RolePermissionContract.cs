using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Roles;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes role permission review and preparation separately from the issuer's credential confirmation.</summary>
internal static class RolePermissionContract
{
    private const string Details = "/{id}/permissions", Proof = "/permissions/antiforgery/token";
    private const string BrowserPending = "BrowserRolePermissionPending", ProofSchema = "RoleAntiforgeryToken";
    private const string RequiredPermissions = "x-required-permissions", EntityTag = "ETag", IfMatch = "If-Match", Csrf = "X-CSRF-TOKEN";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$", HandlePattern = "^[0-9a-f]{32}$";
    private const int VersionLength = 66, ProofLength = 4096;

    private const string Id = "id";
    private const string Ok = "200";
    private const string Allowed = "allowed";
    private const string Granted = "granted";
    private const string Handle = "handle";
    private const string Precondition = "Use the strong ETag from the reviewed role grants. Missing returns 428; malformed or stale returns 412.";
    private const string ProofDescription = "Native request token bound to this browser session and role permission preparation purpose.";

    /// <summary>Publishes both persisted grants and closes only the mapped transport's real schemas.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var path = browser ? RoleDirectoryRules.BrowserPath : RoleDirectoryRules.ApiPath;
        if (document.Paths.TryGetValue(path + Details, out var item))
        {
            foreach (var entry in item.Operations!)
            {
                Describe(document, entry.Value, browser, local: false);
                Resource(entry.Value, entry.Key == HttpMethod.Put, browser);
            }
        }
        if (browser && document.Paths.TryGetValue(path + Proof, out var proof))
        {
            Describe(document, proof.Operations![HttpMethod.Get], browser, local: true);
            UserContract.CloseSchema(document, ProofSchema);
        }
        foreach (var name in new[] { nameof(RolePermissionReview), nameof(RolePermissionChange), browser ? BrowserPending : nameof(RolePermissionPending) })
        {
            UserContract.CloseSchema(document, name);
        }
        RefineSchemas(document);
    }

    /// <summary>Requires the conjunction of the role grant and administrator assignment grant for document visibility.</summary>
    private static void Describe(OpenApiDocument document, OpenApiOperation operation, bool browser, bool local)
    {
        UserContract.Describe(document, operation, RolePermissionRules.Permission, browser, local);
        operation.Extensions![RequiredPermissions] = new JsonNodeExtension(new JsonArray(RolePermissionRules.Permission, RolePermissionRules.AssignPermission));
    }

    /// <summary>Requires the reviewed version and independent browser proof only for preparation, without claiming issuer confirmation.</summary>
    private static void Resource(OpenApiOperation operation, bool prepare, bool browser)
    {
        operation.Parameters =
        [
            new OpenApiParameter
            {
                Name = Id,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = RoleDirectoryRules.IdLength }
            }
        ];
        if (!prepare)
        {
            ((OpenApiResponse)operation.Responses![Ok]).Headers![EntityTag] = new OpenApiHeader { Required = true, Schema = Version() };
            return;
        }
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = IfMatch,
            In = ParameterLocation.Header,
            Required = true,
            Description = Precondition,
            Schema = Version()
        });
        if (browser)
        {
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = Csrf,
                In = ParameterLocation.Header,
                Required = true,
                Description = ProofDescription,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = ProofLength }
            });
        }
    }

    /// <summary>Bounds each catalogue value and the opaque API command handle independently of generator inference.</summary>
    private static void RefineSchemas(OpenApiDocument document)
    {
        var schemas = document.Components?.Schemas;
        if (schemas?.TryGetValue(nameof(RolePermissionReview), out var review) == true && review is OpenApiSchema { Properties: { } fields })
        {
            foreach (var name in new[] { Allowed, Granted })
            {
                if (fields[name] is OpenApiSchema { Items: OpenApiSchema value })
                {
                    value.MinLength = 1;
                    value.MaxLength = RolePermissionRules.PermissionLength;
                }
            }
        }
        if (schemas?.TryGetValue(nameof(RolePermissionPending), out var pending) == true && pending is OpenApiSchema { Properties: { } pendingFields })
        {
            ((OpenApiSchema)pendingFields[Handle]).Pattern = HandlePattern;
        }
    }

    /// <summary>Describes the exact canonical strong role version accepted on the wire.</summary>
    private static OpenApiSchema Version() => new() { Type = JsonSchemaType.String, Pattern = VersionPattern, MinLength = VersionLength, MaxLength = VersionLength };
}
