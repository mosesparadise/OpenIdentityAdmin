using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks deletion-only document visibility and the independent bodyless review, admission and retained job contracts.</summary>
internal static class AccountDeletionContractAssertions
{
    private const string Api = "/api/v1/users", Browser = "/bff/api/v1/users", Detail = "/{id}";
    private const string Review = "/deletion", Job = "/deletion-job", Resume = "/resume", Proof = "/deletion/antiforgery/token";
    private const string Grant = "users.delete", Paths = "paths", Get = "get", Delete = "delete", Post = "post";
    private const string Components = "components", Schemas = "schemas", Properties = "properties", Required = "required";
    private const string Responses = "responses", Headers = "headers", Content = "content", Json = "application/json", Schema = "schema", Ref = "$ref";
    private const string Operation = "operationId", Permission = "x-required-permission", Downstream = "x-downstream-api-version", Security = "security";
    private const string Mfa = "x-persisted-mfa-max-age-exclusive-seconds", Body = "requestBody", Parameters = "parameters", Name = "name";
    private const string IfMatch = "If-Match", Csrf = "X-CSRF-TOKEN", Id = "id", ETag = "ETag", Location = "Location", Pattern = "pattern";
    private const string Cache = "Cache-Control", Constant = "const", NoStore = "no-store", Ok = "200", Accepted = "202";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$", Prefix = "#/components/schemas/", Enum = "enum", State = "state";
    private const string ReviewSchema = "AccountStatus", ReceiptSchema = "AccountDeletionReceipt", StatusSchema = "AccountDeletionStatus";
    private const string ApiSecurity = "[{\"AdminBearer\":[]}]", BrowserSecurity = "[{\"BrowserSession\":[]}]";
    private const int FreshSeconds = 300;
    private const string JobId = "jobId", JobPattern = "^(?!0{32}$)[0-9a-f]{32}$";
    private static readonly string[] OtherGrants = ["users.read", "users.write", "users.disable", "users.recovery"];
    private static readonly string[] StatusStatuses = [Ok, "400", "401", "403", "404", "503"];
    private static readonly string[] ReadStatuses = [Ok, "400", "401", "403", "404", "409", "503"];
    private static readonly string[] WriteStatuses = [Accepted, "400", "401", "403", "404", "409", "412", "428", "503"];
    private static readonly string[] ReviewFields = ["enabled", "expiresAt", Id, "userName"];
    private static readonly string[] ReceiptFields = ["expiresAt", "jobId", "statusUrl"], StatusFields = ["expiresAt", "jobId", State, "userId"];
    private static readonly string[] States = ["completed", "intervention-required", "pending"];
    private const string ReadApi = "GetAccountDeletionReview", DeleteApi = "DeleteAccount", StatusApi = "GetAccountDeletionStatus", ResumeApi = "ResumeAccountDeletion";
    private const string ReadBrowser = "GetBrowserAccountDeletionReview", DeleteBrowser = "DeleteBrowserAccount";
    private const string StatusBrowser = "GetBrowserAccountDeletionStatus", ResumeBrowser = "ResumeBrowserAccountDeletion", ProofBrowser = "GetBrowserAccountDeletionAntiforgery";

    /// <summary>Requires current deletion authority for every operation and excludes unrelated editor and directory permissions.</summary>
    internal static void Require(JsonNode document, bool browser)
    {
        var root = browser ? Browser : Api;
        foreach (var grant in OtherGrants)
        {
            var denied = PermissionContract.Create(document.AsObject(), new HashSet<string>([grant], StringComparer.Ordinal));
            Assert.Null(denied[Paths]?[root + Detail]?[Delete]);
            foreach (var suffix in new[] { Detail + Review, Detail + Job, Detail + Job + Resume, Proof })
            {
                Assert.Null(denied[Paths]?[root + suffix]);
            }
            Assert.Null(denied[Components]?[Schemas]?[ReceiptSchema]);
            Assert.Null(denied[Components]?[Schemas]?[StatusSchema]);
        }
        var visible = PermissionContract.Create(document.AsObject(), new HashSet<string>([Grant], StringComparer.Ordinal));
        Assert.Null(visible[Paths]?[root]);
        Assert.Null(visible[Paths]?[root + Detail]?[Get]);
        Check(visible[Paths]![root + Detail + Review]![Get]!, browser, false, browser ? ReadBrowser : ReadApi, ReviewSchema);
        Check(visible[Paths]![root + Detail]![Delete]!, browser, true, browser ? DeleteBrowser : DeleteApi, ReceiptSchema);
        Check(visible[Paths]![root + Detail + Job]![Get]!, browser, false, browser ? StatusBrowser : StatusApi, StatusSchema);
        Check(visible[Paths]![root + Detail + Job + Resume]![Post]!, browser, true, browser ? ResumeBrowser : ResumeApi, ReceiptSchema);
        RequireSchemas(visible[Components]![Schemas]!);
        if (browser)
        {
            var proof = visible[Paths]![root + Proof]![Get]!;
            Assert.Equal(ProofBrowser, proof[Operation]!.GetValue<string>());
            Assert.Equal(Grant, proof[Permission]!.GetValue<string>());
            Assert.Null(proof[Downstream]);
            Assert.Null(proof[Mfa]);
        }
    }

    /// <summary>Requires the exact closed output and independent finite job states without profile fields in retained job evidence.</summary>
    private static void RequireSchemas(JsonNode schemas)
    {
        UserDirectoryContractAssertions.RequireFields(schemas[ReviewSchema]!, ReviewFields);
        UserDirectoryContractAssertions.RequireFields(schemas[ReceiptSchema]!, ReceiptFields);
        UserDirectoryContractAssertions.RequireFields(schemas[StatusSchema]!, StatusFields);
        Assert.Equal(JobPattern, schemas[ReceiptSchema]![Properties]![JobId]![Pattern]!.GetValue<string>());
        Assert.Equal(JobPattern, schemas[StatusSchema]![Properties]![JobId]![Pattern]!.GetValue<string>());
        Assert.Equal(States, schemas[StatusSchema]![Properties]![State]![Enum]!.AsArray().Select(value => value!.GetValue<string>()).Order(StringComparer.Ordinal));
    }

    /// <summary>Checks native authentication, unchanged API version, no-store metadata and mandatory fresh conditional writes.</summary>
    private static void Check(JsonNode operation, bool browser, bool write, string operationId, string schema)
    {
        Assert.Equal(operationId, operation[Operation]!.GetValue<string>());
        Assert.Equal(Grant, operation[Permission]!.GetValue<string>());
        Assert.Equal(browser ? BrowserSecurity : ApiSecurity, operation[Security]!.ToJsonString());
        Assert.Equal(browser ? 1 : (int?)null, operation[Downstream]?.GetValue<int>());
        Assert.Equal(write ? FreshSeconds : (int?)null, operation[Mfa]?.GetValue<int>());
        Assert.Null(operation[Body]);
        Assert.Equal(write ? WriteStatuses : schema == StatusSchema ? StatusStatuses : ReadStatuses, operation[Responses]!.AsObject().Select(value => value.Key).Order(StringComparer.Ordinal));
        string[] names = write ? browser ? [IfMatch, Csrf, Id] : [IfMatch, Id] : [Id];
        var parameters = operation[Parameters]!.AsArray();
        Assert.Equal(names, parameters.Select(value => value![Name]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(parameters, value => Assert.True(value![Required]!.GetValue<bool>()));
        foreach (var response in operation[Responses]!.AsObject())
        {
            Assert.Equal(NoStore, response.Value![Headers]![Cache]![Schema]![Constant]!.GetValue<string>());
        }
        var success = operation[Responses]![write ? Accepted : Ok]!;
        Assert.Equal(Prefix + schema, success[Content]![Json]![Schema]![Ref]!.GetValue<string>());
        var headers = success[Headers]!;
        if (write)
        {
            Assert.Null(headers[ETag]);
            Assert.True(headers[Location]![Required]!.GetValue<bool>());
            Assert.Equal(VersionPattern, parameters.Single(value => value![Name]!.GetValue<string>() == IfMatch)![Schema]![Pattern]!.GetValue<string>());
        }
        else
        {
            Assert.Null(headers[Location]);
            Assert.True(headers[ETag]![Required]!.GetValue<bool>());
            Assert.Equal(VersionPattern, headers[ETag]![Schema]![Pattern]!.GetValue<string>());
        }
    }
}
