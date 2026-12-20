using System.Collections.Frozen;
using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks permission projections against each actual native generated document and independent reader grants.</summary>
internal static class PermissionContractAssertions
{
    private const string Paths = "paths";
    private const string Components = "components";
    private const string Schemas = "schemas";
    private const string Security = "securitySchemes";
    private const string Read = "applications.read";
    private const string Write = "applications.write";
    private const string Grants = "grants.revoke";
    private const string Disable = "applications.disable";
    private const string Get = "get";
    private const string Post = "post";
    private const string Api = "/api/v1/applications";
    private const string Bff = "/bff/api/v1/applications";
    private const string Retire = "/{id}/retirement";
    private const string Antiforgery = "/antiforgery";
    private const string Credential = "ApplicationCredentialOutput";

    private const string Credentials = "applications.credentials";
    private const string Reference = "$ref";
    private const string SchemaPrefix = "#/components/schemas/";
    private const string RequestBody = "requestBody";
    private const string Content = "content";
    private const string MediaType = "application/json";
    private const string Schema = "schema";
    private static readonly (string Suffix, string Body, bool Writer, bool Operator)[] ManagedOperations =
    [
        (string.Empty, "ApplicationCreate", true, false),
        ("/native-registrations", "ApplicationNativeCreate", true, false),
        ("/browser-registrations", "ApplicationBrowserCreate", true, false),
        ("/device-registrations", "ApplicationDeviceCreate", true, false),
        ("/machine-registrations", "ApplicationMachineCreate", true, false),
        ("/web-key-registrations", "ApplicationKeyWebCreate", true, true),
        ("/machine-key-registrations", "ApplicationKeyMachineCreate", true, true),
        ("/{id}/key-replacements", "ApplicationKeyReplacement", false, true)
    ];

    /// <summary>Verifies distinct read and write surfaces, conjunctive permission checks, component pruning and source immutability.</summary>
    internal static void Require(JsonObject original, bool browser)
    {
        var source = original.ToJsonString();
        RequireDashboard(original, browser);
        RequireInventory(original, browser);
        var path = browser ? Bff : Api;
        var read = Project(original, Read);
        Assert.NotNull(read[Paths]?[path]?[Get]);
        Assert.Null(read[Paths]?[path]?[Post]);
        Assert.Null(read[Components]?[Schemas]?[Credential]);
        Assert.NotEmpty(read[Components]![Security]!.AsObject());
        var write = Project(original, Write);
        Assert.Null(write[Paths]?[path]?[Get]);
        Assert.NotNull(write[Paths]?[path]?[Post]);
        Assert.NotNull(write[Components]?[Schemas]?[Credential]);
        Assert.Null(Project(original, Disable)[Paths]?[path + Retire]?[Post]);
        Assert.NotNull(Project(original, Disable, Grants)[Paths]?[path + Retire]?[Post]);
        Assert.Empty(Project(original)[Paths]!.AsObject());
        if (browser)
        {
            Assert.Null(read[Paths]?[path + Antiforgery]);
        }
        Assert.Equal(source, original.ToJsonString());
        RequireProfiles(read, path, writer: false, credentialOperator: false);
        RequireProfiles(write, path, writer: true, credentialOperator: false);
        RequireProfiles(Project(original, Credentials), path, writer: false, credentialOperator: true);
        RequireProfiles(Project(original, Write, Credentials), path, writer: true, credentialOperator: true);
        RequireRecursiveSchemas(original, path);
        RequireLiteralAndInheritedSecurity(original, path);
    }

    /// <summary>Checks each profile's registration or replacement operation and its request schema for four independently chosen reader roles.</summary>
    private static void RequireProfiles(JsonObject document, string collection, bool writer, bool credentialOperator)
    {
        foreach (var (suffix, body, needsWrite, needsCredential) in ManagedOperations)
        {
            var visible = (!needsWrite || writer) && (!needsCredential || credentialOperator);
            var operation = document[Paths]?[collection + suffix]?[Post];
            Assert.Equal(visible, operation is not null);
            Assert.Equal(visible, document[Components]?[Schemas]?[body] is not null);
            if (visible)
            {
                Assert.Equal(SchemaPrefix + body, operation![RequestBody]![Content]![MediaType]![Schema]![Reference]!.GetValue<string>());
            }
        }
    }

    /// <summary>Verifies shared and recursive references, ordinary schema property names, and rejection of unresolved or remote references.</summary>
    private static void RequireRecursiveSchemas(JsonObject original, string path)
    {
        const string SecurityProperty = "security";
        const string LinksProperty = "links";
        const string Parent = "parent";
        const string Responses = "responses";
        const string Success = "200";
        const string Description = "description";
        const string DescriptionValue = "Synthetic projection test";
        const string Content = "content";
        const string MediaType = "application/json";
        const string Schema = "schema";
        const string Absent = "Absent";
        const string Remote = "https://example.test/schema";
        const string Nested = "nested/path";
        var source = original.DeepClone().AsObject();
        var schemas = source[Components]![Schemas]!.AsObject();
        const string root = "ProjectionTestRoot";
        const string child = "ProjectionTestShared";
        const string prefix = "#/components/schemas/";
        const string reference = "$ref";
        const string properties = "properties";
        var fields = new JsonObject
        {
            [SecurityProperty] = new JsonObject { [reference] = prefix + child },
            [LinksProperty] = new JsonObject { [reference] = prefix + child }
        };
        schemas[root] = new JsonObject { [properties] = fields };
        schemas[child] = new JsonObject { [properties] = new JsonObject { [Parent] = new JsonObject { [reference] = prefix + root } } };
        source[Paths]![path]![Get]![Responses]![Success] = new JsonObject
        {
            [Description] = DescriptionValue,
            [Content] = new JsonObject { [MediaType] = new JsonObject { [Schema] = new JsonObject { [reference] = prefix + root } } }
        };
        var kept = Project(source, Read)[Components]![Schemas]!;
        Assert.True(JsonNode.DeepEquals(schemas[root], kept[root]));
        Assert.True(JsonNode.DeepEquals(schemas[child], kept[child]));
        Assert.Null(Project(source, Write)[Components]![Schemas]?[root]);
        foreach (var unresolved in new[] { prefix + Absent, Remote, prefix + Nested })
        {
            fields[SecurityProperty]![reference] = unresolved;
            Assert.Throws<InvalidDataException>(() => Project(source, Read));
        }
    }

    /// <summary>Distinguishes literal example data from JSON references and retains only root security actually inherited by visible operations.</summary>
    private static void RequireLiteralAndInheritedSecurity(JsonObject original, string path)
    {
        const string hidden = "HiddenRootOnly";
        const string scheme = "type";
        const string schemeType = "http";
        const string rootSecurity = "security";
        const string example = "example";
        const string reference = "$ref";
        const string literal = "#/components/schemas/HiddenOnly";
        var source = original.DeepClone().AsObject();
        var operation = source[Paths]![path]![Get]!.AsObject();
        source[Components]![Security]![hidden] = new JsonObject { [scheme] = schemeType };
        source[rootSecurity] = new JsonArray(new JsonObject { [hidden] = new JsonArray() });
        operation[example] = new JsonObject { [reference] = literal };
        var scoped = Project(source, Read);
        Assert.Null(scoped[Components]?[Security]?[hidden]);
        Assert.Null(scoped[rootSecurity]);
        operation.Remove(rootSecurity);
        var inherited = Project(source, Read);
        Assert.NotNull(inherited[Components]?[Security]?[hidden]);
    }

    /// <summary>Creates an independent test permission snapshot for each projection of the same source.</summary>
    private static JsonObject Project(JsonObject source, params string[] grants) =>
        PermissionContract.Create(source, grants.ToFrozenSet(StringComparer.Ordinal));

    /// <summary>Require independent read visibility and both grants to expose the write and confirmation schema.</summary>
    private static void RequireDashboard(JsonObject original, bool browser)
    {
        const string view = "configuration.read", evaluate = "configuration.evaluate", confirmation = "EvaluationConfirmation";
        const string api = "/api/v1/configuration-health", proxy = "/bff/api/v1/configuration-health", suffix = "/{id}/evaluations";
        var root = browser ? proxy : api;
        var reader = Project(original, view);
        Assert.NotNull(reader[Paths]?[root]?[Get]);
        Assert.Null(reader[Paths]?[root + suffix]);
        Assert.Null(reader[Components]?[Schemas]?[confirmation]);
        Assert.Null(Project(original, evaluate)[Paths]?[root + suffix]);
        var writer = Project(original, view, evaluate);
        Assert.NotNull(writer[Paths]?[root + suffix]?[Post]);
        Assert.NotNull(writer[Components]?[Schemas]?[confirmation]);
    }

    /// <summary>Grant only the inventory operation and remove its entire model graph when authority is absent.</summary>
    private static void RequireInventory(JsonObject original, bool browser)
    {
        const string grant = "keys.read", api = "/api/v1/key-inventory", proxy = "/bff/api/v1/key-inventory";
        const string report = "InventoryReport", entry = "InventoryEntry", certificate = "CertificateInfo", closed = "additionalProperties";
        var root = browser ? proxy : api;
        var allowed = Project(original, grant);
        var denied = Project(original, Read);
        Assert.NotNull(allowed[Paths]?[root]?[Get]);
        Assert.Null(allowed[Paths]?[root]?[Post]);
        Assert.Null(denied[Paths]?[root]);
        foreach (var schema in new[] { report, entry, certificate })
        {
            Assert.False(allowed[Components]?[Schemas]?[schema]?[closed]?.GetValue<bool>());
            Assert.Null(denied[Components]?[Schemas]?[schema]);
        }
    }
}
