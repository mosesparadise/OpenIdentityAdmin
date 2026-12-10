using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Users;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes protected account deletion and retained job observation without exposing a job to unrelated account grants.</summary>
internal static class AccountDeletionContract
{
    private const string Detail = "/{id}", ProofSuffix = "/antiforgery/token", ProofSchema = "UserAntiforgeryToken";
    private const string Id = "id", Ok = "200", Accepted = "202", EntityTag = "ETag", Location = "Location";
    private const string JobId = "jobId", State = "state", StatusUrl = "statusUrl";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$", JobPattern = "^(?!0{32}$)[0-9a-f]{32}$";
    private const string ApiStatusPattern = "^/api/v1/users/[^/?#]+/deletion-job$", BrowserStatusPattern = "^/bff/api/v1/users/[^/?#]+/deletion-job$";
    private const int VersionLength = 66;
    private const string Condition = "Use the strong ETag from the deletion review for admission, or the current job ETag for resumption. Missing returns 428; malformed or stale returns 412.";
    private const string ProofDescription = "Native request token bound to this live browser session and the account deletion purpose.";
    private const string ReviewVersion = "Deletion-specific version bound to the reviewed subject and current eligibility.";
    private const string JobVersion = "Independent version of this subject's retained deletion job.";
    private const string StatusLocation = "Fixed authorized status resource for the original subject; retained after its live profile is removed.";

    /// <summary>Marks only mapped version-one operations and closes the actual native review, status and receipt schemas.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var root = browser ? UserDirectoryRules.BrowserPath : UserDirectoryRules.ApiPath;
        Describe(document, root + Detail + AccountDeletionRules.ReviewSuffix, HttpMethod.Get, browser, job: false);
        Describe(document, root + Detail, HttpMethod.Delete, browser, job: false);
        Describe(document, root + Detail + AccountDeletionRules.JobSuffix, HttpMethod.Get, browser, job: true);
        Describe(document, root + Detail + AccountDeletionRules.JobSuffix + AccountDeletionRules.ResumeSuffix, HttpMethod.Post, browser, job: true);
        if (browser && document.Paths.TryGetValue(root + AccountDeletionRules.ReviewSuffix + ProofSuffix, out var proof))
        {
            UserContract.Describe(document, proof.Operations![HttpMethod.Get], AccountDeletionRules.Permission, browser, local: true);
            UserContract.CloseSchema(document, ProofSchema);
        }
        UserContract.CloseSchema(document, nameof(AccountStatus));
        UserContract.CloseSchema(document, nameof(AccountDeletionReceipt));
        UserContract.CloseSchema(document, nameof(AccountDeletionStatus));
        RefineSchemas(document, browser);
    }

    /// <summary>Requires current deletion authority, strong conditional bodyless writes and original persisted MFA freshness.</summary>
    private static void Describe(OpenApiDocument document, string path, HttpMethod method, bool browser, bool job)
    {
        if (!document.Paths.TryGetValue(path, out var item) || item.Operations?.TryGetValue(method, out var operation) != true || operation is null)
        {
            return;
        }
        UserContract.Describe(document, operation, AccountDeletionRules.Permission, browser);
        operation.Parameters =
        [
            new OpenApiParameter
            {
                Name = Id,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MinLength = 1, MaxLength = UserDirectoryRules.IdLength }
            }
        ];
        if (method == HttpMethod.Get)
        {
            ((OpenApiResponse)operation.Responses![Ok]).Headers![EntityTag] = new OpenApiHeader
            {
                Description = job ? JobVersion : ReviewVersion,
                Required = true,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = VersionPattern, MinLength = VersionLength, MaxLength = VersionLength }
            };
            return;
        }
        UserProfileContract.Mutation(operation, method, browser, ProofDescription, Condition);
        ((OpenApiResponse)operation.Responses![Accepted]).Headers![Location] = new OpenApiHeader
        {
            Description = StatusLocation,
            Required = true,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = browser ? BrowserStatusPattern : ApiStatusPattern, MaxLength = AccountDeletionRules.PathLength }
        };
    }

    /// <summary>Publishes the finite job states, canonical identifier and same-surface status URL grammar.</summary>
    private static void RefineSchemas(OpenApiDocument document, bool browser)
    {
        foreach (var name in new[] { nameof(AccountDeletionStatus), nameof(AccountDeletionReceipt) })
        {
            if (document.Components?.Schemas?.TryGetValue(name, out var value) != true || value is not OpenApiSchema { Properties: { } fields })
            {
                continue;
            }
            ((OpenApiSchema)fields[JobId]).Pattern = JobPattern;
            if (name == nameof(AccountDeletionStatus))
            {
                ((OpenApiSchema)fields[State]).Enum = [JsonValue.Create(AccountDeletionRules.Pending), JsonValue.Create(AccountDeletionRules.Completed),
                    JsonValue.Create(AccountDeletionRules.InterventionRequired)];
            }
            else
            {
                ((OpenApiSchema)fields[StatusUrl]).Pattern = browser ? BrowserStatusPattern : ApiStatusPattern;
            }
        }
    }
}
