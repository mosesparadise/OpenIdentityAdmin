using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Verifies the editor's independently specified wire contract and the documentation visible to each user grant.</summary>
internal static class UserProfileContractAssertions
{
    private const string BrowserPath = "/bff/api/v1/users";
    private const string ApiPath = "/api/v1/users";
    private const string DetailsPath = "/{id}";
    private const string ProofPath = "/antiforgery/token";
    private const string Read = "users.read";
    private const string Write = "users.write";
    private const string Paths = "paths";
    private const string Get = "get";
    private const string Post = "post";
    private const string Put = "put";
    private const string OperationId = "operationId";
    private const string CreateApi = "CreateUser";
    private const string CreateBrowser = "CreateBrowserUser";
    private const string ReadApi = "GetUserProfile";
    private const string ReadBrowser = "GetBrowserUserProfile";
    private const string UpdateApi = "UpdateUserProfile";
    private const string UpdateBrowser = "UpdateBrowserUserProfile";
    private const string ReadProof = "GetBrowserUserAntiforgery";
    private const string Security = "security";
    private const string Permission = "x-required-permission";
    private const string Downstream = "x-downstream-api-version";
    private const string Mfa = "x-persisted-mfa-max-age-exclusive-seconds";
    private const int FreshSeconds = 300;
    private const string BrowserSecurity = "[{\"BrowserSession\":[]}]";
    private const string ApiSecurity = "[{\"AdminBearer\":[]}]";
    private const string Input = "UserProfileInput";
    private const string Details = "UserProfileDetails";
    private const string RolesPath = "/{id}/roles", Assign = "RoleAssignment", Memberships = "UserRoleMemberships", Assigned = "AssignedRole";
    private static readonly string[] MembershipFields = ["expiresAt", "roles", "userId"], RoleFields = ["id", "name"], AssignmentFields = ["roleId"];
    private const string Proof = "UserAntiforgeryToken";
    private const string Properties = "properties";
    private const string Email = "email";
    private const string Type = "type";
    private const string Components = "components";
    private const string Schemas = "schemas";
    private const string Responses = "responses";
    private const string Headers = "headers";
    private const string Cache = "Cache-Control";
    private const string Schema = "schema";
    private const string Constant = "const";
    private const string NoStore = "no-store";
    private const string Version = "ETag";
    private const string IfMatch = "If-Match";
    private const string Csrf = "X-CSRF-TOKEN";
    private const string Parameters = "parameters";
    private const string Required = "required";
    private const string Pattern = "pattern";
    private const string VersionPattern = "^\"[0-9a-f]{64}\"$";
    private const string Name = "name";
    private const string Conflict = "409";
    private const string PreconditionFailed = "412";
    private const string PreconditionRequired = "428";
    private const string Created = "201";
    private const string Ok = "200";
    private const string Content = "content";
    private const string Json = "application/json";
    private const string Reference = "$ref";
    private const string SchemaPrefix = "#/components/schemas/";
    private static readonly string[] ProofFields = ["requestToken"];
    private static readonly string[] InputFields = [Email, "userName"];
    private static readonly string[] DetailsFields = [Email, "enabled", "expiresAt", "id", "userName"];
    private static readonly string[] NullableText = ["null", "string"];

    private const string RemovalPath = "/{id}/roles/removals", RemovalApi = "RemoveUserRole", RemovalBrowser = "RemoveBrowserUserRole";

    /// <summary>Filters using independently selected read-only and write-only principals, then checks the reachable operation and schema inventories.</summary>
    internal static void Require(JsonNode document, bool browser)
    {
        var path = browser ? BrowserPath : ApiPath;
        var reader = PermissionContract.Create(document.AsObject(), new HashSet<string>([Read], StringComparer.Ordinal));
        Assert.NotNull(reader[Paths]![path]![Get]);
        Assert.Null(reader[Paths]![path]![Post]);
        Assert.Null(reader[Paths]![path + DetailsPath]);
        Assert.Null(reader[Paths]![path + ProofPath]);
        foreach (var name in new[] { Input, Details, Proof })
        {
            Assert.Null(reader[Components]![Schemas]![name]);
        }
        RequireAccountActions(document, reader, path, browser, unlock: false);
        RequireAccountActions(document, reader, path, browser, unlock: true);
        RequireRecovery(document, reader, path, browser);
        var writer = PermissionContract.Create(document.AsObject(), new HashSet<string>([Write], StringComparer.Ordinal));
        Assert.Null(writer[Paths]![path]![Get]);
        var create = writer[Paths]![path]![Post]!;
        var get = writer[Paths]![path + DetailsPath]![Get]!;
        var put = writer[Paths]![path + DetailsPath]![Put]!;
        RequireProfile(create, browser, Post, browser ? CreateBrowser : CreateApi);
        RequireProfile(get, browser, Get, browser ? ReadBrowser : ReadApi);
        RequireProfile(put, browser, Put, browser ? UpdateBrowser : UpdateApi);
        var schemas = writer[Components]![Schemas]!;
        Assert.Null(reader[Paths]?[path + RolesPath]);
        RequireRemoval(reader, writer, path, browser);
        var memberships = writer[Paths]![path + RolesPath]!;
        Assert.Equal(Write, memberships[Get]![Permission]!.GetValue<string>());
        Assert.Equal(FreshSeconds, memberships[Post]![Mfa]!.GetValue<int>());
        UserDirectoryContractAssertions.RequireFields(schemas[Memberships]!, MembershipFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Assigned]!, RoleFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Assign]!, AssignmentFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Input]!, InputFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Details]!, DetailsFields);
        foreach (var name in new[] { Input, Details })
        {
            Assert.Equal(NullableText, schemas[name]![Properties]![Email]![Type]!.AsArray().Select(node => node!.GetValue<string>()).Order(StringComparer.Ordinal));
        }
        if (browser)
        {
            var token = writer[Paths]![path + ProofPath]![Get]!;
            Assert.Equal(ReadProof, token[OperationId]!.GetValue<string>());
            RequireAccess(token, browser, local: true);
            Assert.Equal(SchemaPrefix + Proof, BodyReference(token[Responses]![Ok]!));
            UserDirectoryContractAssertions.RequireFields(schemas[Proof]!, ProofFields);
        }
    }

    private static readonly string[] DisableFields = ["confirmed", "reason"], StatusFields = ["enabled", "expiresAt", "id", "userName"];

    private static readonly string[] UnlockFields = ["confirmed"], LockFields = ["enabled", "expiresAt", "id", "locked", "userName"];

    /// <summary>Proves the independent action grant sees both action operations and only their bounded schemas.</summary>
    private static void RequireAccountActions(JsonNode document, JsonNode reader, string path, bool browser, bool unlock)
    {
        const string Disable = "users.disable", Unlock = "users.unlock", DisablePath = "/{id}/disable", UnlockPath = "/{id}/unlock";
        const string DisableProof = "/disable/antiforgery/token", UnlockProof = "/unlock/antiforgery/token";
        var grant = unlock ? Unlock : Disable;
        var actionPath = unlock ? UnlockPath : DisablePath;
        const string Body = "DisableUser", Status = "AccountStatus", UnlockBody = "UnlockUser", Lock = "AccountLockout";
        var projected = PermissionContract.Create(document.AsObject(), new HashSet<string>([grant], StringComparer.Ordinal));
        Assert.Null(reader[Paths]?[path + actionPath]);
        Assert.Null(projected[Paths]?[path]);
        Assert.Null(projected[Paths]?[path + DetailsPath]);
        var action = projected[Paths]![path + actionPath]!;
        RequireAccess(action[Get]!, browser, local: false, grant);
        RequireAccess(action[Post]!, browser, local: false, grant);
        Assert.Equal(FreshSeconds, action[Post]![Mfa]!.GetValue<int>());
        Assert.NotNull(action[Post]![Responses]![PreconditionFailed]);
        Assert.NotNull(action[Post]![Responses]![PreconditionRequired]);
        var parameters = action[Post]![Parameters]!.AsArray();
        Assert.Contains(parameters, value => value![Name]!.GetValue<string>() == IfMatch && value[Required]!.GetValue<bool>());
        Assert.Equal(browser, parameters.Any(value => value![Name]!.GetValue<string>() == Csrf && value[Required]!.GetValue<bool>()));
        if (browser)
        {
            RequireAccess(projected[Paths]![path + (unlock ? UnlockProof : DisableProof)]![Get]!, browser, local: true, grant);
        }
        var schemas = projected[Components]![Schemas]!;
        UserDirectoryContractAssertions.RequireFields(schemas[unlock ? UnlockBody : Body]!, unlock ? UnlockFields : DisableFields);
        UserDirectoryContractAssertions.RequireFields(schemas[unlock ? Lock : Status]!, unlock ? LockFields : StatusFields);
    }

    /// <summary>Checks the recovery-only grant, closed request, concurrency header and browser-specific proof.</summary>
    private static void RequireRecovery(JsonNode document, JsonNode reader, string path, bool browser)
    {
        const string Grant = "users.recovery", Suffix = "/recovery-requests", Body = "RequestUserRecovery";
        var projected = PermissionContract.Create(document.AsObject(), new HashSet<string>([Grant], StringComparer.Ordinal));
        var resource = path + DetailsPath + Suffix;
        Assert.Null(reader[Paths]?[resource]);
        var action = projected[Paths]![resource]!;
        RequireAccess(action[Get]!, browser, local: false, Grant);
        RequireAccess(action[Post]!, browser, local: false, Grant);
        Assert.Equal(FreshSeconds, action[Post]![Mfa]!.GetValue<int>());
        Assert.NotNull(action[Post]![Responses]![PreconditionFailed]);
        Assert.NotNull(action[Post]![Responses]![PreconditionRequired]);
        var parameters = action[Post]![Parameters]!.AsArray();
        Assert.Contains(parameters, entry => entry![Name]!.GetValue<string>() == IfMatch && entry[Required]!.GetValue<bool>());
        Assert.Equal(browser, parameters.Any(entry => entry![Name]!.GetValue<string>() == Csrf && entry[Required]!.GetValue<bool>()));
        if (browser)
        {
            RequireAccess(projected[Paths]![path + Suffix + ProofPath]![Get]!, browser, local: true, Grant);
        }
        UserDirectoryContractAssertions.RequireFields(projected[Components]![Schemas]![Body]!, UnlockFields);
    }

    /// <summary>Requires the closed role selection, original membership version, appropriate proof and the complete result for removal.</summary>
    private static void RequireRemoval(JsonNode reader, JsonNode writer, string path, bool browser)
    {
        const string Body = "requestBody";
        Assert.Null(reader[Paths]?[path + RemovalPath]);
        var operation = writer[Paths]![path + RemovalPath]![Post]!;
        RequireAccess(operation, browser, local: false);
        Assert.Equal(browser ? RemovalBrowser : RemovalApi, operation[OperationId]!.GetValue<string>());
        Assert.Equal(FreshSeconds, operation[Mfa]!.GetValue<int>());
        Assert.True(operation[Body]![Required]!.GetValue<bool>());
        Assert.Equal(SchemaPrefix + Assign, BodyReference(operation[Body]!));
        var success = operation[Responses]![Ok]!;
        Assert.Equal(SchemaPrefix + Memberships, BodyReference(success));
        Assert.True(success[Headers]![Version]![Required]!.GetValue<bool>());
        Assert.Equal(VersionPattern, success[Headers]![Version]![Schema]![Pattern]!.GetValue<string>());
        Assert.NotNull(operation[Responses]![PreconditionFailed]);
        Assert.NotNull(operation[Responses]![PreconditionRequired]);
        var parameters = operation[Parameters]!.AsArray();
        Assert.Contains(parameters, p => p![Name]!.GetValue<string>() == IfMatch && p[Required]!.GetValue<bool>());
        Assert.Equal(browser, parameters.Any(p => p![Name]!.GetValue<string>() == Csrf && p[Required]!.GetValue<bool>()));
    }

    /// <summary>Checks fresh authority and exact version and CSRF preconditions for each successful representation or mutation.</summary>
    private static void RequireProfile(JsonNode operation, bool browser, string verb, string name)
    {
        Assert.Equal(name, operation[OperationId]!.GetValue<string>());
        RequireAccess(operation, browser, local: false);
        var responses = operation[Responses]!;
        Assert.NotNull(responses[Conflict]);
        Assert.Equal(verb == Put, responses[PreconditionFailed] is not null);
        Assert.Equal(verb == Put, responses[PreconditionRequired] is not null);
        var success = responses[verb == Post ? Created : Ok]!;
        Assert.Equal(SchemaPrefix + Details, BodyReference(success));
        var header = success[Headers]![Version]!;
        Assert.True(header[Required]!.GetValue<bool>());
        Assert.Equal(VersionPattern, header[Schema]![Pattern]!.GetValue<string>());
        Assert.Equal(verb == Get ? (int?)null : FreshSeconds, operation[Mfa]?.GetValue<int>());
        if (verb != Get)
        {
            const string Request = "requestBody";
            Assert.Equal(SchemaPrefix + Input, BodyReference(operation[Request]!));
            Assert.True(operation[Request]![Required]!.GetValue<bool>());
        }
        var parameters = operation[Parameters]?.AsArray() ?? [];
        Assert.Equal(browser && verb != Get, parameters.Any(p => p![Name]!.GetValue<string>() == Csrf && p[Required]!.GetValue<bool>()));
        var match = parameters.SingleOrDefault(p => p![Name]!.GetValue<string>() == IfMatch);
        Assert.Equal(verb == Put, match is not null);
        if (match is not null)
        {
            Assert.True(match[Required]!.GetValue<bool>());
            Assert.Equal(VersionPattern, match[Schema]![Pattern]!.GetValue<string>());
        }
    }

    /// <summary>Checks the exact role of the browser-local proof and the uncacheable responses on both host surfaces.</summary>
    private static void RequireAccess(JsonNode operation, bool browser, bool local, string permission = Write)
    {
        Assert.Equal(permission, operation[Permission]!.GetValue<string>());
        Assert.Equal(browser ? BrowserSecurity : ApiSecurity, operation[Security]!.ToJsonString());
        Assert.Equal(browser && !local ? 1 : (int?)null, operation[Downstream]?.GetValue<int>());
        foreach (var response in operation[Responses]!.AsObject())
        {
            Assert.Equal(NoStore, response.Value![Headers]![Cache]![Schema]![Constant]!.GetValue<string>());
        }
    }

    /// <summary>Reads the referenced successful response or request schema from the sole supported JSON media type.</summary>
    private static string BodyReference(JsonNode body) => body[Content]![Json]![Schema]![Reference]!.GetValue<string>();
}
