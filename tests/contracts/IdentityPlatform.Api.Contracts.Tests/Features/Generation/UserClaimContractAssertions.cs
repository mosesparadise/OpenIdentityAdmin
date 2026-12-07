using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Documentation;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Generation;

/// <summary>Checks the independent managed-claim wire inventory, conditional write and permission-filtered disclosure.</summary>
internal static class UserClaimContractAssertions
{
    private const string Api = "/api/v1/users", Browser = "/bff/api/v1/users", Resource = "/{id}/claims", ProofPath = "/claims/antiforgery/token";
    private const string Read = "users.read", Write = "users.write", Unrelated = "users.recovery";
    private const string Paths = "paths", Get = "get", Post = "post", OperationId = "operationId";
    private const string Components = "components", Schemas = "schemas", Properties = "properties";
    private const string Details = "UserClaimAssignments", Input = "AssignUserClaim", Option = "ClaimOption", Proof = "UserAntiforgeryToken";
    private const string Responses = "responses", Headers = "headers", Schema = "schema", Content = "content", Json = "application/json", Reference = "$ref";
    private const string Parameters = "parameters", Name = "name", Required = "required", RequestBody = "requestBody";
    private const string Permission = "x-required-permission", Security = "security", Downstream = "x-downstream-api-version";
    private const string Mfa = "x-persisted-mfa-max-age-exclusive-seconds", IfMatch = "If-Match", Csrf = "X-CSRF-TOKEN", Version = "ETag";
    private const string Pattern = "pattern", VersionPattern = "^\"[0-9a-f]{64}\"$", Ok = "200";
    private const string Cache = "Cache-Control", Constant = "const", NoStore = "no-store", Prefix = "#/components/schemas/";
    private const string BrowserSecurity = "[{\"BrowserSession\":[]}]", ApiSecurity = "[{\"AdminBearer\":[]}]";
    private const string MaximumItems = "maxItems", MaximumLength = "maxLength", Items = "items";
    private const string BrowserAssign = "AssignBrowserUserClaim", BrowserGet = "GetBrowserUserClaims", ApiGet = "GetUserClaims";
    private const string BrowserProof = "GetBrowserUserClaimAntiforgery", TokenField = "requestToken";
    private const string OptionsField = "options", AssignmentsField = "assignments", TypeField = "type", ValueField = "value", ValuesField = "values";
    private const int FreshSeconds = 300, Types = 16, Values = 16, Assignments = 128, TypeLength = 32, ValueLength = 64;
    private static readonly string[] DetailFields = ["assignments", "decisionExpiresAtUtc", "id", "options", "userName"];
    private static readonly string[] InputFields = ["type", "value"], OptionFields = ["type", "values"];
    private static readonly string[] ReadStatuses = [Ok, "400", "401", "403", "404", "409", "503"];
    private static readonly string[] WriteStatuses = [Ok, "400", "401", "403", "404", "409", "412", "428", "503"];
    private static readonly string[] Methods = [Get, Post];

    /// <summary>Requires write-only visibility on both surfaces and hides the entire claim schema graph from other grants.</summary>
    internal static void Require(JsonNode document, bool browser)
    {
        var path = browser ? Browser : Api;
        foreach (var grant in new[] { Read, Unrelated })
        {
            var denied = PermissionContract.Create(document.AsObject(), new HashSet<string>([grant], StringComparer.Ordinal));
            Assert.Null(denied[Paths]?[path + Resource]);
            Assert.Null(denied[Paths]?[path + ProofPath]);
            foreach (var name in new[] { Details, Input, Option })
            {
                Assert.Null(denied[Components]?[Schemas]?[name]);
            }
        }
        var writer = PermissionContract.Create(document.AsObject(), new HashSet<string>([Write], StringComparer.Ordinal));
        Assert.Null(writer[Paths]?[path]?[Get]);
        var route = writer[Paths]![path + Resource]!.AsObject();
        Assert.Equal(Methods, route.Select(item => item.Key).Order(StringComparer.Ordinal));
        RequireOperation(route[Get]!, browser, write: false);
        RequireOperation(route[Post]!, browser, write: true);
        RequireSchemas(writer[Components]![Schemas]!);
        if (browser)
        {
            RequireProof(writer[Paths]![path + ProofPath]![Get]!, writer[Components]![Schemas]!);
        }
        else
        {
            Assert.Null(document[Paths]?[path + ProofPath]);
        }
    }

    /// <summary>Requires the exact grant, native security, fresh mutation authority and success representation.</summary>
    private static void RequireOperation(JsonNode operation, bool browser, bool write)
    {
        var expected = browser ? (write ? BrowserAssign : BrowserGet) : (write ? Input : ApiGet);
        Assert.Equal(expected, operation[OperationId]!.GetValue<string>());
        RequireAccess(operation, browser, local: false);
        Assert.Equal(write ? FreshSeconds : (int?)null, operation[Mfa]?.GetValue<int>());
        var responses = operation[Responses]!;
        Assert.Equal(write ? WriteStatuses : ReadStatuses, responses.AsObject().Select(item => item.Key).Order(StringComparer.Ordinal));
        Assert.Equal(Prefix + Details, BodyReference(responses[Ok]!));
        var version = responses[Ok]![Headers]![Version]!;
        Assert.True(version[Required]!.GetValue<bool>());
        Assert.Equal(VersionPattern, version[Schema]![Pattern]!.GetValue<string>());
        if (write)
        {
            Assert.True(operation[RequestBody]![Required]!.GetValue<bool>());
            Assert.Equal(Prefix + Input, BodyReference(operation[RequestBody]!));
        }
        else
        {
            Assert.Null(operation[RequestBody]);
        }
        RequirePreconditions(operation, browser, write);
    }

    /// <summary>Checks the strong reviewed version and independent browser proof without introducing write preconditions on reads.</summary>
    private static void RequirePreconditions(JsonNode operation, bool browser, bool write)
    {
        var parameters = operation[Parameters]?.AsArray() ?? [];
        var version = parameters.SingleOrDefault(item => item![Name]!.GetValue<string>() == IfMatch);
        Assert.Equal(write, version is not null);
        if (version is not null)
        {
            Assert.True(version[Required]!.GetValue<bool>());
            Assert.Equal(VersionPattern, version[Schema]![Pattern]!.GetValue<string>());
        }
        var csrf = parameters.SingleOrDefault(item => item![Name]!.GetValue<string>() == Csrf);
        Assert.Equal(browser && write, csrf is not null);
        if (csrf is not null)
        {
            Assert.True(csrf[Required]!.GetValue<bool>());
        }
    }

    /// <summary>Checks exact closed payloads and the finite catalogue and assignment limits independently of the DTO implementation.</summary>
    private static void RequireSchemas(JsonNode schemas)
    {
        UserDirectoryContractAssertions.RequireFields(schemas[Details]!, DetailFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Input]!, InputFields);
        UserDirectoryContractAssertions.RequireFields(schemas[Option]!, OptionFields);
        var details = schemas[Details]![Properties]!;
        Assert.Equal(Types, details[OptionsField]![MaximumItems]!.GetValue<int>());
        Assert.Equal(Prefix + Option, details[OptionsField]![Items]![Reference]!.GetValue<string>());
        Assert.Equal(Assignments, details[AssignmentsField]![MaximumItems]!.GetValue<int>());
        Assert.Equal(Prefix + Input, details[AssignmentsField]![Items]![Reference]!.GetValue<string>());
        Assert.Equal(TypeLength, schemas[Input]![Properties]![TypeField]![MaximumLength]!.GetValue<int>());
        Assert.Equal(ValueLength, schemas[Input]![Properties]![ValueField]![MaximumLength]!.GetValue<int>());
        var options = schemas[Option]![Properties]!;
        Assert.Equal(TypeLength, options[TypeField]![MaximumLength]!.GetValue<int>());
        Assert.Equal(Values, options[ValuesField]![MaximumItems]!.GetValue<int>());
        Assert.Equal(ValueLength, options[ValuesField]![Items]![MaximumLength]!.GetValue<int>());
    }

    /// <summary>Requires a browser-local token with no downstream mapping, mutation authority or upstream version.</summary>
    private static void RequireProof(JsonNode operation, JsonNode schemas)
    {
        Assert.Equal(BrowserProof, operation[OperationId]!.GetValue<string>());
        RequireAccess(operation, browser: true, local: true);
        Assert.Null(operation[Mfa]);
        Assert.Null(operation[RequestBody]);
        Assert.Null(operation[Responses]![Ok]![Headers]?[Version]);
        Assert.Equal(Prefix + Proof, BodyReference(operation[Responses]![Ok]!));
        RequirePreconditions(operation, browser: true, write: false);
        UserDirectoryContractAssertions.RequireFields(schemas[Proof]!, [TokenField]);
    }

    /// <summary>Checks exact permission and authentication metadata and no-store on every advertised response.</summary>
    private static void RequireAccess(JsonNode operation, bool browser, bool local)
    {
        Assert.Equal(Write, operation[Permission]!.GetValue<string>());
        Assert.Equal(browser ? BrowserSecurity : ApiSecurity, operation[Security]!.ToJsonString());
        Assert.Equal(browser && !local ? 1 : (int?)null, operation[Downstream]?.GetValue<int>());
        foreach (var response in operation[Responses]!.AsObject())
        {
            Assert.Equal(NoStore, response.Value![Headers]![Cache]![Schema]![Constant]!.GetValue<string>());
        }
    }

    /// <summary>Reads the referenced shape from the sole supported JSON media type.</summary>
    private static string BodyReference(JsonNode body) => body[Content]![Json]![Schema]![Reference]!.GetValue<string>();
}
