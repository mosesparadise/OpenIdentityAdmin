using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks the directory's independently specified wire fields, read grant and permission-filtered documentation.</summary>
internal static class UserDirectoryContractAssertions
{
    private const string ListBrowser = "ListBrowserUsers";
    private const string ListApi = "ListUsers";
    private const string ApplicationGrant = "applications.read";
    private const string NoStore = "no-store";
    private const string Headers = "headers";
    private const string Cache = "Cache-Control";
    private const string Schema = "schema";
    private const string Constant = "const";
    private const string ApiPath = "/api/v1/users";
    private const string BrowserPath = "/bff/api/v1/users";
    private const string Paths = "paths";
    private const string Get = "get";
    private static readonly string[] CollectionMethods = [Get, "post"];
    private const string Grant = "users.read";
    private const string Components = "components";
    private const string Schemas = "schemas";
    private const string ApiRoles = "/api/v1/roles", BrowserRoles = "/bff/api/v1/roles", RoleGrant = "roles.read";
    private const string ListRoles = "ListRoles", ListBrowserRoles = "ListBrowserRoles", RoleSummary = "RoleSummary", RolePage = "RolePage";
    private static readonly string[] RoleFields = ["id", "name", "reserved"];
    private const string Summary = "UserSummary";
    private const string Page = "UserPage";
    private const string Properties = "properties";
    private const string Required = "required";
    private const string Additional = "additionalProperties";
    private const string Name = "name";
    private const string OperationId = "operationId";
    private const string Permission = "x-required-permission";
    private const string Downstream = "x-downstream-api-version";
    private const string Security = "security";
    private const string Parameters = "parameters";
    private const string Responses = "responses";
    private const string BrowserSecurity = "[{\"BrowserSession\":[]}]";
    private const string ApiSecurity = "[{\"AdminBearer\":[]}]";
    private static readonly string[] SummaryFields = ["enabled", "id", "userName"];
    private static readonly string[] PageFields = ["expiresAt", "hasMore", "items", "page", "pageSize"];

    private static readonly string[] QueryNames = ["page", "pageSize", "search"];

    /// <summary>Requires the classified read method and matching security, field inventory and visibility on both surfaces.</summary>
    internal static void Require(JsonNode document, bool browser)
    {
        UserProfileContractAssertions.Require(document, browser);
        Verify(document, browser, browser ? BrowserPath : ApiPath, Grant, browser ? ListBrowser : ListApi, Summary, SummaryFields, Page, CollectionMethods);
        Verify(document, browser, browser ? BrowserRoles : ApiRoles, RoleGrant, browser ? ListBrowserRoles : ListRoles,
            RoleSummary, RoleFields, RolePage, [Get]);
    }

    /// <summary>Checks a directory operation against its independent public field, method and authority inventory.</summary>
    private static void Verify(JsonNode document, bool browser, string path, string grant, string operationId,
        string summary, string[] summaryFields, string page, string[] methods)
    {
        var route = document[Paths]![path]!.AsObject();
        Assert.Equal(methods, route.Select(operation => operation.Key).Order(StringComparer.Ordinal));
        var operation = route[Get]!;
        Assert.Equal(operationId, operation[OperationId]!.GetValue<string>());
        Assert.Equal(grant, operation[Permission]!.GetValue<string>());
        Assert.Equal(browser ? BrowserSecurity : ApiSecurity, operation[Security]!.ToJsonString());
        Assert.Equal(browser ? 1 : (int?)null, operation[Downstream]?.GetValue<int>());
        Assert.Equal(QueryNames, operation[Parameters]!.AsArray().Select(p => p![Name]!.GetValue<string>()).Order(StringComparer.Ordinal));
        foreach (var response in operation[Responses]!.AsObject())
        {
            Assert.Equal(NoStore, response.Value![Headers]![Cache]![Schema]![Constant]!.GetValue<string>());
        }
        var visible = PermissionContract.Create(document.AsObject(), new HashSet<string>([grant], StringComparer.Ordinal));
        Assert.NotNull(visible[Paths]?[path]?[Get]);
        RequireFields(visible[Components]![Schemas]![summary]!, summaryFields);
        RequireFields(visible[Components]![Schemas]![page]!, PageFields);
        var denied = PermissionContract.Create(document.AsObject(), new HashSet<string>([ApplicationGrant], StringComparer.Ordinal));
        Assert.Null(denied[Paths]?[path]);
        Assert.Null(denied[Components]?[Schemas]?[summary]);
        Assert.Null(denied[Components]?[Schemas]?[page]);
    }

    /// <summary>Rejects extra fields, optional private data and schema definitions that permit unrecognized properties.</summary>
    internal static void RequireFields(JsonNode schema, string[] expected)
    {
        Assert.False(schema[Additional]!.GetValue<bool>());
        Assert.Equal(expected, schema[Properties]!.AsObject().Select(field => field.Key).Order(StringComparer.Ordinal));
        Assert.Equal(expected, schema[Required]!.AsArray().Select(field => field!.GetValue<string>()).Order(StringComparer.Ordinal));
    }
}
