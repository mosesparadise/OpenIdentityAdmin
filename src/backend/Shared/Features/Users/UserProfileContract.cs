using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Identity.Authentication;
using IdentityPlatform.Core.Features.Users;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes the versioned account editor, including the exact browser proof and the resource-bound concurrency precondition.</summary>
internal static class UserProfileContract
{
    private const string DetailsSuffix = "/{id}";
    private const string ProofSuffix = "/antiforgery/token";
    private const string ProofSchema = "UserAntiforgeryToken";
    private const string Id = "id";
    private const string UserName = "userName";
    private const string UserNamePattern = "^[A-Za-z0-9._@+-]{1,256}$";
    private const string IfMatch = "If-Match";
    private const string EntityTag = "ETag";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string FreshMfa = "x-persisted-mfa-max-age-exclusive-seconds";
    private const string Ok = "200";
    private const string Created = "201";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$";
    private const int VersionLength = 66;
    private const int ProofLength = 4096;
    private const string RecoveryCondition = "Supply the strong ETag from the reviewed account.";
    private const string RecoveryVersion = "Strong ETag for the recovery request.";
    private const string UnlockCondition = "Supply the strong ETag from the reviewed sign-in lockout.";
    private const string UnlockVersion = "Strong ETag for this account lockout decision.";
    private const string DisableCondition = "Supply the strong ETag from the reviewed account disablement status.";
    private const string DisableVersion = "Strong ETag for this account disablement decision.";
    private const string Reason = "reason", Confirmed = "confirmed";
    private const string ClaimCondition = "Supply the strong ETag from the latest review of this user’s claim assignments and catalogue.";
    private const string ClaimVersion = "Strong ETag for the account, current choices and existing managed assignments.";
    private const string ClaimProof = "Native request token issued for this browser session and the user claim assignment purpose.";
    private const string MembershipVersion = "Strong ETag for the selected user and the complete current set of assigned roles.";
    private const string MembershipCondition = "Use the strong ETag from the latest membership response for this user.";
    private const string VersionDescription = "Strong ETag bound to this account and its current Identity version.";
    private const string Precondition = "Use the strong ETag from the latest account response. A missing header returns 428. A malformed or stale value returns 412.";
    private const string ProofDescription = "Native request token issued for this browser session and the account mutation purpose.";

    /// <summary>Adds metadata only to the operations present on the current host's versioned user routes.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var path = browser ? UserDirectoryRules.BrowserPath : UserDirectoryRules.ApiPath;
        Describe(document, path, HttpMethod.Post, browser);
        Describe(document, path + DetailsSuffix, HttpMethod.Get, browser);
        Describe(document, path + DetailsSuffix, HttpMethod.Put, browser);
        var membership = path + DetailsSuffix + UserRoleMemberships.Suffix;
        Describe(document, membership, HttpMethod.Get, browser, membership: true);
        Describe(document, membership, HttpMethod.Post, browser, membership: true);
        Describe(document, membership + UserRoleMemberships.RemovalSuffix, HttpMethod.Post, browser, membership: true);
        DescribeAccountActions(document, path, browser);
        DescribeClaims(document, path, browser);
        UserContract.CloseSchema(document, nameof(UserRoleMemberships));
        UserContract.CloseSchema(document, nameof(AssignedRole));
        UserContract.CloseSchema(document, nameof(RoleAssignment));
        if (browser)
        {
            Describe(document, path + ProofSuffix, HttpMethod.Get, browser, proof: true);
            UserContract.CloseSchema(document, ProofSchema);
        }
        UserContract.CloseSchema(document, nameof(UserProfileInput));
        UserContract.CloseSchema(document, nameof(UserProfileDetails));
        if (document.Components?.Schemas?.TryGetValue(nameof(UserProfileInput), out var input) == true &&
            input is OpenApiSchema { Properties: { } fields } && fields.TryGetValue(UserName, out var property) && property is OpenApiSchema name)
        {
            name.Pattern = UserNamePattern;
        }
    }

    /// <summary>Describes claim-specific concurrency and proof requirements in the two permission-filtered contracts.</summary>
    private static void DescribeClaims(OpenApiDocument document, string path, bool browser)
    {
        var target = path + DetailsSuffix + UserClaimAssignments.Suffix;
        Describe(document, target, HttpMethod.Get, browser, condition: ClaimCondition, version: ClaimVersion);
        Describe(document, target, HttpMethod.Post, browser, condition: ClaimCondition, version: ClaimVersion, proofDescription: ClaimProof);
        if (browser)
        {
            Describe(document, path + UserClaimAssignments.Suffix + ProofSuffix, HttpMethod.Get, browser, proof: true);
        }
        UserContract.CloseSchema(document, nameof(AssignUserClaim));
        UserContract.CloseSchema(document, nameof(ClaimOption));
        const string Values = "values";
        if (document.Components?.Schemas?.TryGetValue(nameof(ClaimOption), out var option) == true &&
            option is OpenApiSchema { Properties: { } fields } && fields[Values] is OpenApiSchema { Items: OpenApiSchema value })
        {
            value.MinLength = 1;
            value.MaxLength = UserClaimRules.ValueLength;
        }
        UserContract.CloseSchema(document, nameof(UserClaimAssignments));
    }

    /// <summary>Declares the exact request, response and permission for each sensitive account action.</summary>
    private static void DescribeAccountActions(OpenApiDocument document, string path, bool browser)
    {
        var disable = path + DetailsSuffix + DisableUser.Suffix;
        Describe(document, disable, HttpMethod.Get, browser, permission: DisableUser.Permission, condition: DisableCondition, version: DisableVersion);
        Describe(document, disable, HttpMethod.Post, browser, permission: DisableUser.Permission, condition: DisableCondition, version: DisableVersion);
        UserContract.CloseSchema(document, nameof(AccountStatus));
        UserContract.CloseSchema(document, nameof(DisableUser));
        if (document.Components?.Schemas?.TryGetValue(nameof(DisableUser), out var disableSchema) == true && disableSchema is OpenApiSchema { Properties: { } reasonFields })
        {
            ((OpenApiSchema)reasonFields[Reason]).Enum = [JsonValue.Create(DisableUser.Offboarding), JsonValue.Create(DisableUser.Security)];
            ((OpenApiSchema)reasonFields[Confirmed]).Enum = [JsonValue.Create(true)];
        }
        var unlock = path + DetailsSuffix + UnlockUser.Suffix;
        Describe(document, unlock, HttpMethod.Get, browser, permission: UnlockUser.Permission, condition: UnlockCondition, version: UnlockVersion);
        Describe(document, unlock, HttpMethod.Post, browser, permission: UnlockUser.Permission, condition: UnlockCondition, version: UnlockVersion);
        UserContract.CloseSchema(document, nameof(AccountLockout));
        UserContract.CloseSchema(document, nameof(UnlockUser));
        if (document.Components?.Schemas?.TryGetValue(nameof(UnlockUser), out var schema) == true && schema is OpenApiSchema { Properties: { } fields })
        {
            ((OpenApiSchema)fields[Confirmed]).Enum = [JsonValue.Create(true)];
        }
        var recovery = path + DetailsSuffix + RequestUserRecovery.Suffix;
        Describe(document, recovery, HttpMethod.Get, browser, permission: RequestUserRecovery.Permission, condition: RecoveryCondition, version: RecoveryVersion);
        Describe(document, recovery, HttpMethod.Post, browser, permission: RequestUserRecovery.Permission, condition: RecoveryCondition, version: RecoveryVersion);
        UserContract.CloseSchema(document, nameof(RequestUserRecovery));
        if (document.Components?.Schemas?.TryGetValue(nameof(RequestUserRecovery), out var recoverySchema) == true && recoverySchema is OpenApiSchema { Properties: { } recoveryFields })
        {
            ((OpenApiSchema)recoveryFields[Confirmed]).Enum = [JsonValue.Create(true)];
        }
        if (browser)
        {
            Describe(document, path + RequestUserRecovery.Suffix + ProofSuffix, HttpMethod.Get, browser, proof: true, permission: RequestUserRecovery.Permission);
            Describe(document, path + UnlockUser.Suffix + ProofSuffix, HttpMethod.Get, browser, proof: true, permission: UnlockUser.Permission);
            Describe(document, path + DisableUser.Suffix + ProofSuffix, HttpMethod.Get, browser, proof: true, permission: DisableUser.Permission);
        }
    }

    /// <summary>Classifies session-local token acquisition separately from the downstream observations and authenticated mutations.</summary>
    private static void Describe(OpenApiDocument document, string path, HttpMethod method, bool browser, bool proof = false, bool membership = false,
        string permission = UserProfileRules.Permission, string? condition = null, string version = VersionDescription, string proofDescription = ProofDescription)
    {
        if (!document.Paths.TryGetValue(path, out var item) || item.Operations?.TryGetValue(method, out var operation) != true || operation is null)
        {
            return;
        }
        UserContract.Describe(document, operation, permission, browser, local: proof);
        if (proof)
        {
            return;
        }
        operation.Parameters = [];
        if (condition is not null || membership || method != HttpMethod.Post)
        {
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = Id,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = UserDirectoryRules.IdLength }
            });
        }
        if (method != HttpMethod.Get)
        {
            Mutation(operation, method, browser, proofDescription, condition: membership ? MembershipCondition : condition);
        }
        var success = condition is null && !membership && method == HttpMethod.Post ? Created : Ok;
        var response = (OpenApiResponse)operation.Responses![success];
        response.Headers![EntityTag] = new OpenApiHeader { Description = membership ? MembershipVersion : version, Required = true, Schema = Version() };
    }

    /// <summary>Documents persisted MFA for both mutations and requires a conditional account version only for replacement.</summary>
    internal static void Mutation(OpenApiOperation operation, HttpMethod method, bool browser, string proofDescription = ProofDescription, string? condition = null)
    {
        operation.Extensions![FreshMfa] = new JsonNodeExtension(JsonValue.Create(AdministratorPolicy.FreshnessSeconds));
        if (condition is not null || method == HttpMethod.Put)
        {
            operation.Parameters!.Add(new OpenApiParameter
            {
                Name = IfMatch,
                In = ParameterLocation.Header,
                Required = true,
                Description = condition ?? Precondition,
                Schema = Version()
            });
        }
        if (browser)
        {
            operation.Parameters!.Add(new OpenApiParameter
            {
                Name = Csrf,
                In = ParameterLocation.Header,
                Required = true,
                Description = proofDescription,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = ProofLength }
            });
        }
    }

    /// <summary>Accepts exactly one quoted lower-case hexadecimal SHA-256 digest on requests and responses.</summary>
    private static OpenApiSchema Version() => new() { Type = JsonSchemaType.String, Pattern = VersionPattern, MinLength = VersionLength, MaxLength = VersionLength };
}
