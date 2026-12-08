using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks the independently specified preparation contract and conjunctive document visibility.</summary>
internal static class RolePermissionContractAssertions
{
    private const string Paths = "paths", Schemas = "schemas", Components = "components", Parameters = "parameters", Name = "name";
    private const string Responses = "responses", Headers = "headers", Permission = "x-required-permission", Permissions = "x-required-permissions";
    private const string Get = "get", Put = "put", RoleGrant = "roles.permissions", AssignGrant = "administrators.assign";
    private const string Mfa = "x-persisted-mfa-max-age-exclusive-seconds", Downstream = "x-downstream-api-version";
    private const string Proof = "/permissions/antiforgery/token", Details = "/{id}/permissions";
    private static readonly string[] ReadStatuses = ["200", "400", "401", "403", "404", "503"];
    private static readonly string[] PrepareStatuses = ["202", "400", "401", "403", "404", "409", "412", "428", "503"];

    private const string BrowserRoot = "/bff/api/v1/roles";
    private const string ApiRoot = "/api/v1/roles";
    private const string ReadGrant = "roles.read";
    private const string OperationId = "operationId";
    private const string ProofOperation = "GetBrowserRolePermissionAntiforgery";
    private const string ApiRead = "GetRolePermissions", BrowserRead = "GetBrowserRolePermissions";
    private const string ApiPrepare = "PrepareRolePermissionChange", BrowserPrepare = "PrepareBrowserRolePermissionChange";
    private const string ReviewSchema = "RolePermissionReview";
    private const string ChangeSchema = "RolePermissionChange";
    private const string BrowserPendingSchema = "BrowserRolePermissionPending";
    private const string PendingSchema = "RolePermissionPending";
    private const string Allowed = "allowed";
    private const string ExpiresAt = "expiresAt";
    private const string Granted = "granted";
    private const string RoleId = "roleId";
    private const string RoleName = "roleName";
    private const string Add = "add";
    private const string Selection = "permission";
    private const string ConfirmationUrl = "confirmationUrl";
    private const string Handle = "handle";
    private const string Security = "security";
    private const string IfMatch = "If-Match";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string Id = "id";
    private const string Required = "required";
    private const string NoStore = "no-store";
    private const string Cache = "Cache-Control";
    private const string Schema = "schema";
    private const string Constant = "const";
    private const string Accepted = "202";
    private const string Ok = "200";
    private const string Location = "Location";
    private const string EntityTag = "ETag";
    private const string Pattern = "pattern";
    private const string BrowserSecurity = "[{\"BrowserSession\":[]}]";
    private const string ApiSecurity = "[{\"AdminBearer\":[]}]";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$";

    /// <summary>Requires both grants for every role permission operation and preserves the independent role directory.</summary>
    internal static void Require(JsonNode document, bool browser)
    {
        var root = browser ? BrowserRoot : ApiRoot;
        var path = root + Details;
        foreach (var grant in new[] { RoleGrant, AssignGrant, ReadGrant })
        {
            var denied = PermissionContract.Create(document.AsObject(), new HashSet<string>([grant], StringComparer.Ordinal));
            Assert.Null(denied[Paths]?[path]);
            Assert.Null(denied[Paths]?[root + Proof]);
        }
        var visible = PermissionContract.Create(document.AsObject(), new HashSet<string>([RoleGrant, AssignGrant], StringComparer.Ordinal));
        Assert.Null(visible[Paths]?[root]);
        var resource = visible[Paths]![path]!;
        Assert.Equal(new[] { Get, Put }, resource.AsObject().Select(entry => entry.Key).Order(StringComparer.Ordinal));
        CheckOperation(resource[Get]!, browser, prepare: false);
        CheckOperation(resource[Put]!, browser, prepare: true);
        if (browser)
        {
            var proof = visible[Paths]![root + Proof]![Get]!;
            Assert.Equal(ProofOperation, proof[OperationId]!.GetValue<string>());
            Assert.Equal(new[] { RoleGrant, AssignGrant }, proof[Permissions]!.AsArray().Select(value => value!.GetValue<string>()));
            Assert.Null(proof[Downstream]);
        }
        var schemas = visible[Components]![Schemas]!;
        UserDirectoryContractAssertions.RequireFields(schemas[ReviewSchema]!, [Allowed, ExpiresAt, Granted, RoleId, RoleName]);
        UserDirectoryContractAssertions.RequireFields(schemas[ChangeSchema]!, [Add, Selection]);
        UserDirectoryContractAssertions.RequireFields(schemas[browser ? BrowserPendingSchema : PendingSchema]!,
            browser ? [ConfirmationUrl, ExpiresAt] : [ExpiresAt, Handle]);
    }

    /// <summary>Separates versioned preparation from final confirmation and prohibits misleading success headers or MFA claims.</summary>
    private static void CheckOperation(JsonNode operation, bool browser, bool prepare)
    {
        Assert.Equal(prepare ? browser ? BrowserPrepare : ApiPrepare : browser ? BrowserRead : ApiRead, operation[OperationId]!.GetValue<string>());
        Assert.Equal(RoleGrant, operation[Permission]!.GetValue<string>());
        Assert.Equal(new[] { RoleGrant, AssignGrant }, operation[Permissions]!.AsArray().Select(value => value!.GetValue<string>()));
        Assert.Equal(browser ? BrowserSecurity : ApiSecurity, operation[Security]!.ToJsonString());
        Assert.Equal(browser ? 1 : (int?)null, operation[Downstream]?.GetValue<int>());
        Assert.Null(operation[Mfa]);
        Assert.Equal(prepare ? PrepareStatuses : ReadStatuses, operation[Responses]!.AsObject().Select(entry => entry.Key).Order(StringComparer.Ordinal));
        string[] expected = prepare ? browser ? [IfMatch, Csrf, Id] : [IfMatch, Id] : [Id];
        var parameters = operation[Parameters]!.AsArray();
        Assert.Equal(expected, parameters.Select(value => value![Name]!.GetValue<string>()).Order(StringComparer.Ordinal));
        Assert.All(parameters, value => Assert.True(value![Required]!.GetValue<bool>()));
        foreach (var response in operation[Responses]!.AsObject())
        {
            Assert.Equal(NoStore, response.Value![Headers]![Cache]![Schema]![Constant]!.GetValue<string>());
        }
        var headers = operation[Responses]![prepare ? Accepted : Ok]![Headers]!;
        Assert.Null(headers[Location]);
        if (prepare)
        {
            Assert.Null(headers[EntityTag]);
        }
        else
        {
            Assert.True(headers[EntityTag]![Required]!.GetValue<bool>());
            Assert.Equal(VersionPattern, headers[EntityTag]![Schema]![Pattern]!.GetValue<string>());
        }
    }
}
