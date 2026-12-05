using IdentityPlatform.Core.Features.Roles;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Publishes custom role creation and browser proof acquisition with independent read and write grants.</summary>
internal static class RoleCreationContract
{
    private const string ProofPath = "/antiforgery/token", ProofSchema = "RoleAntiforgeryToken";

    private const string RoleProof = "Native request token issued for this browser session and the role creation purpose.";

    /// <summary>Defines authentication, original MFA freshness, cookie proof and closed request and result schemas for mapped operations.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var path = browser ? RoleDirectoryRules.BrowserPath : RoleDirectoryRules.ApiPath;
        if (document.Paths.TryGetValue(path, out var roles) && roles.Operations?.TryGetValue(HttpMethod.Post, out var create) == true)
        {
            UserContract.Describe(document, create, RoleCreation.Permission, browser);
            create.Parameters = [];
            UserProfileContract.Mutation(create, HttpMethod.Post, browser, RoleProof);
            UserContract.CloseSchema(document, nameof(RoleCreation));
            UserContract.CloseSchema(document, nameof(CreatedRole));
        }
        if (browser && document.Paths.TryGetValue(path + ProofPath, out var proof) && proof.Operations?.TryGetValue(HttpMethod.Get, out var get) == true)
        {
            UserContract.Describe(document, get, RoleCreation.Permission, browser, local: true);
            UserContract.CloseSchema(document, ProofSchema);
        }
    }
}
