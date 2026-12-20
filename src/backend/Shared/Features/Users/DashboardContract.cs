using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.ConfigurationHealth;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describe fixed rule inspection and confirmed single-application checks on both management surfaces.</summary>
internal static class DashboardContract
{
    private const string Permissions = "x-required-permissions", Id = "id", Confirmed = "confirmed", Match = "If-Match";
    private const string Read = "Up to ten applications ordered by ID. Use lowercase hyphenated GUIDs. Continue with the original filters. Times except expiresAt are UTC epoch seconds. The lifetime filter includes invalid settings.";
    private const string Run = "Check the complete fixed rule set for one live application with recent MFA. Refresh after any ambiguous response before deciding whether to check again.";
    private const string Condition = "Strong tag formed by quoting the observed applicationId, a period and its revision. Copy revision exactly, including all zeros only when returned.";
    private const string Proof = "Use the current application request token from /bff/api/v1/applications/antiforgery.";
    private const string GuidPattern = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";
    private const string IdentifierPattern = "^" + GuidPattern + "$";
    private const string TagPattern = "^\"" + GuidPattern + "[.]" + GuidPattern + "\"$";
    private const string Evaluation = "/{id}/evaluations";

    /// <summary>Keep schema reachability tied to the grant combination required on the corresponding route.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        var root = browser ? DashboardRules.BrowserPath : DashboardRules.ApiPath;
        if (document.Paths.TryGetValue(root, out var collection) && collection.Operations?.TryGetValue(HttpMethod.Get, out var get) == true)
        {
            UserContract.Describe(document, get, DashboardRules.Read, browser);
            get.Description = Read;
            get.Parameters = [
                new OpenApiParameter { Name = DashboardQuery.Target, In = ParameterLocation.Query, Schema = Identifier() },
                Filter(DashboardQuery.Status, DashboardQuery.Open, DashboardQuery.Resolved, DashboardQuery.Clean, DashboardQuery.Pending,
                    DashboardQuery.Retired, DashboardQuery.Running, DashboardQuery.Interrupted),
                Filter(DashboardQuery.Check, DashboardRules.Redirect, DashboardRules.Pkce, DashboardRules.Scope, DashboardRules.Expiry, DashboardRules.Excessive),
                Filter(DashboardQuery.Cursor)];
            Observation(document, nameof(DashboardPage));
            Observation(document, nameof(DashboardItem));
            Observation(document, nameof(DashboardIssue));
        }
        if (document.Paths.TryGetValue(root + Evaluation, out var item) && item.Operations?.TryGetValue(HttpMethod.Post, out var post) == true)
        {
            DescribeWrite(document, browser, post);
        }
    }

    /// <summary>Require one strong target-specific precondition and application proof for browser writes.</summary>
    private static void DescribeWrite(OpenApiDocument document, bool browser, OpenApiOperation post)
    {
        UserContract.Describe(document, post, DashboardRules.Evaluate, browser);
        post.Description = Run;
        post.Extensions![Permissions] = new JsonNodeExtension(new JsonArray(DashboardRules.Evaluate, DashboardRules.Read));
        post.Parameters = [
            new OpenApiParameter { Name = Id, In = ParameterLocation.Path, Required = true, Schema = Identifier() },
            new OpenApiParameter { Name = Match, In = ParameterLocation.Header, Required = true, Description = Condition,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = TagPattern } }];
        UserProfileContract.Mutation(post, HttpMethod.Post, browser, Proof);
        UserContract.CloseSchema(document, nameof(EvaluationReceipt));
        UserContract.CloseSchema(document, nameof(EvaluationConfirmation));
        if (document.Components?.Schemas?[nameof(EvaluationConfirmation)] is OpenApiSchema { Properties: { } fields })
        {
            ((OpenApiSchema)fields[Confirmed]).Enum = [JsonValue.Create(true)];
        }
    }

    /// <summary>Keep resource IDs in the same lowercase canonical representation as the read operation.</summary>
    private static OpenApiSchema Identifier() => new() { Type = JsonSchemaType.String, Pattern = IdentifierPattern };

    /// <summary>Bound cursor length and advertise only the exact accepted filter vocabulary.</summary>
    private static OpenApiParameter Filter(string name, params string[] choices) => new()
    {
        Name = name,
        In = ParameterLocation.Query,
        Schema = new OpenApiSchema
        {
            Type = JsonSchemaType.String,
            MaxLength = DashboardQuery.MaximumField,
            Enum = choices.Length == 0 ? null : choices.Select(value => (JsonNode)JsonValue.Create(value)!).ToList()
        }
    };

    private const string Reason = "reason", Application = "applicationId", Version = "version", Zero = "0";

    /// <summary>Publish numeric observations as JSON integers and preserve the actual optional timestamps.</summary>
    private static void Observation(OpenApiDocument document, string name)
    {
        UserContract.CloseSchema(document, name);
        if (document.Components?.Schemas?[name] is not OpenApiSchema { Properties: { } fields })
        {
            return;
        }
        foreach (var field in fields.Values.OfType<OpenApiSchema>())
        {
            if (field.Type?.HasFlag(JsonSchemaType.Integer) == true)
            {
                field.Type &= ~JsonSchemaType.String;
                field.Pattern = null;
                field.Minimum = Zero;
            }
        }
        if (name == nameof(DashboardItem))
        {
            fields[Application] = Identifier();
        }
        if (name == nameof(DashboardIssue))
        {
            ((OpenApiSchema)fields[Version]).Enum = [JsonValue.Create(DashboardRules.Version)];
            ((OpenApiSchema)fields[Reason]).Enum = [JsonValue.Create(DashboardRules.Redirect), JsonValue.Create(DashboardRules.Pkce),
                JsonValue.Create(DashboardRules.Scope), JsonValue.Create(DashboardRules.Expiry),
                JsonValue.Create(DashboardRules.Excessive), JsonValue.Create(DashboardRules.Invalid)];
        }
    }
}
