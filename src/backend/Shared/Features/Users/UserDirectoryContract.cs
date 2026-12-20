using System.Globalization;
using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Audit;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Describes the same finite directory page through independently authenticated bearer and browser operations.</summary>
internal static class UserDirectoryContract
{
    private const string SearchDescription = "Literal username prefix using ASP.NET Core Identity normalization.";
    private const string RoleSearchDescription = "Literal role name prefix using ASP.NET Core Identity normalization.";
    private const string MinimumPage = "1";
    private const string IntegerFormat = "int32";

    /// <summary>Documents only the mapped route and keeps its original authority, cache and pagination requirements explicit.</summary>
    internal static void Apply(OpenApiDocument document, bool browser)
    {
        Audit(document, browser);
        DashboardContract.Apply(document, browser);
        InventoryContract.Apply(document, browser);
        Access(document, browser);
        SubjectContract.Apply(document, browser, Proof);
        RoleCreationContract.Apply(document, browser);
        RolePermissionContract.Apply(document, browser);
        AccountDeletionContract.Apply(document, browser);
        Describe(document, browser, browser ? UserDirectoryRules.BrowserPath : UserDirectoryRules.ApiPath, UserDirectoryRules.Permission,
            SearchDescription, nameof(UserSummary), nameof(UserPage));
        Describe(document, browser, browser ? RoleDirectoryRules.BrowserPath : RoleDirectoryRules.ApiPath, RoleDirectoryRules.Permission,
            RoleSearchDescription, nameof(RoleSummary), nameof(RolePage));
    }

    private const int IdentifierLength = 36;
    private const string Journals = " Omit journal for platform events. Browser and ticket journals omit actor and target IDs and reject those filters. Use Browser actions for browser and Ticket actions for ticket. Committed applies only to these two journals and is their only outcome. It means the transition was recorded, including login denial.";
    private const string AuditId = "Use a nonzero lowercase GUID with hyphens (8-4-4-4-12).";
    private const string AuditWindow = "Exact action, outcome and object IDs. Defaults to the last 7 days. Supply both UTC seconds (yyyy-MM-ddTHH:mm:ssZ), up to 31 days, end exclusive. Continue with unchanged filters.";

    /// <summary>Document the separate audit grant, time range and cursor on both management documents.</summary>
    private static void Audit(OpenApiDocument document, bool browser)
    {
        if (!browser && document.Paths.TryGetValue(SessionAuditRules.Path, out var access) &&
            access.Operations?.TryGetValue(HttpMethod.Get, out var authority) == true)
        {
            UserContract.Describe(document, authority, AuditRules.Permission, browser);
            UserContract.CloseSchema(document, nameof(SessionAuditAccess));
        }
        if (document.Paths.TryGetValue(browser ? AuditRules.BrowserPath : AuditRules.ApiPath, out var path) &&
            path.Operations?.TryGetValue(HttpMethod.Get, out var get) == true)
        {
            UserContract.Describe(document, get, AuditRules.Permission, browser);
            get.Description = browser ? AuditWindow + Journals : AuditWindow;
            get.Parameters = [Field(AuditQuery.ActorField), Field(AuditQuery.TargetField), Field(AuditQuery.ActionField),
                Field(AuditQuery.OutcomeField), Field(AuditQuery.Start), Field(AuditQuery.End), Field(AuditQuery.Cursor)];
            get.Parameters.Add(Number(AuditQuery.PageSize, ApplicationListQuery.MaximumSize, ApplicationListQuery.DefaultSize));
            if (browser)
            {
                get.Parameters.Add(Field(SessionAuditRules.Journal));
            }
            AuditFields(get, browser);
            UserContract.CloseSchema(document, nameof(AuditEntry));
            UserContract.CloseSchema(document, nameof(AuditPage));
        }
    }

    /// <summary>Expose session filters only on the browser document.</summary>
    private static void AuditFields(OpenApiOperation get, bool browser)
    {
        foreach (var parameter in get.Parameters!.Where(field => field.Name != AuditQuery.PageSize))
        {
            var schema = (OpenApiSchema)parameter.Schema!;
            schema.MaxLength = AuditQuery.MaxField;
            if (parameter.Name is AuditQuery.ActorField or AuditQuery.TargetField)
            {
                ((OpenApiParameter)parameter).Description = AuditId;
                schema.MinLength = schema.MaxLength = IdentifierLength;
            }
            IEnumerable<string>? choices = parameter.Name switch
            {
                SessionAuditRules.Journal => [SessionAuditRules.Browser, SessionAuditRules.Ticket],
                AuditQuery.ActionField when browser => [.. AuditRules.Actions, .. SessionAuditRules.Transitions, .. SessionAuditRules.Mutations],
                AuditQuery.OutcomeField when browser => [.. AuditRules.Outcomes, SessionAuditRules.Committed],
                AuditQuery.ActionField => AuditRules.Actions,
                AuditQuery.OutcomeField => AuditRules.Outcomes,
                _ => null
            };
            if (choices is not null)
            {
                schema.Enum = [.. choices.Order(StringComparer.Ordinal).Select(value => JsonValue.Create(value)!)];
            }
        }
    }

    private const string Reason = "reason", Confirmed = "confirmed";
    private const string Proof = "Native antiforgery proof for grant withdrawal on this browser generation.";
    private const string ProofSchema = "AccessAntiforgeryToken";
    private const string Window = "Newest first. Exact filters. Supply both UTC boundaries (yyyy-MM-ddTHH:mm:ssZ), up to 31 days, end exclusive. Continue with unchanged filters.";

    /// <summary>Publishes independent read capabilities and the confirmed MFA-bound single authorization command.</summary>
    private static void Access(OpenApiDocument document, bool browser)
    {
        var prefix = browser ? AccessRoutes.Browser : AccessRoutes.Api;
        foreach (var route in new[] { AccessRoutes.Grants, AccessRoutes.Tokens, AccessRoutes.Sessions })
        {
            if (document.Paths.TryGetValue(prefix + route, out var path) && path.Operations?.TryGetValue(HttpMethod.Get, out var get) == true)
            {
                UserContract.Describe(document, get, route == AccessRoutes.Sessions ? AccessRoutes.SessionRead : AccessRoutes.GrantRead, browser);
                get.Description = Window;
                get.Parameters = [Field(AccessQuery.User), Field(AccessQuery.State), Field(AccessQuery.Start), Field(AccessQuery.End),
                    Field(AccessQuery.Cursor), Number(AccessQuery.PageSize, ApplicationListQuery.MaximumSize, ApplicationListQuery.DefaultSize)];
                if (route != AccessRoutes.Sessions)
                {
                    get.Parameters.Add(Field(AccessQuery.Application));
                }
                UserContract.CloseSchema(document, nameof(AccessEntry));
                UserContract.CloseSchema(document, nameof(AccessPage));
            }
        }
        if (document.Paths.TryGetValue(prefix + AccessRoutes.Revoke, out var command) && command.Operations?.TryGetValue(HttpMethod.Post, out var post) == true)
        {
            UserContract.Describe(document, post, AccessRoutes.Withdraw, browser);
            UserProfileContract.Mutation(post, HttpMethod.Post, browser, Proof);
            UserContract.CloseSchema(document, nameof(RevokeAccess));
            UserContract.CloseSchema(document, nameof(RevokedAccess));
            if (document.Components?.Schemas?[nameof(RevokeAccess)] is OpenApiSchema { Properties: { } fields })
            {
                ((OpenApiSchema)fields[Reason]).Enum = [JsonValue.Create(RevokeAccess.Request), JsonValue.Create(RevokeAccess.Security)];
                ((OpenApiSchema)fields[Confirmed]).Enum = [JsonValue.Create(true)];
            }
        }
        if (browser && document.Paths.TryGetValue(prefix + AccessRoutes.Proof, out var proof) && proof.Operations?.TryGetValue(HttpMethod.Get, out var token) == true)
        {
            UserContract.Describe(document, token, AccessRoutes.Withdraw, browser, local: true);
            UserContract.CloseSchema(document, ProofSchema);
        }
    }

    /// <summary>Publishes the bounded field grammar shared by the browser and API.</summary>
    internal static OpenApiParameter Field(string name) => new()
    {
        Name = name,
        In = ParameterLocation.Query,
        Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = name == AccessQuery.User ? AccessQuery.SubjectLength : AccessQuery.MaximumField }
    };

    /// <summary>Declares the common paging grammar, actual authority and closed result shapes for a mapped Identity directory.</summary>
    private static void Describe(OpenApiDocument document, bool browser, string route, string permission, string search, string row, string page)
    {
        if (!document.Paths.TryGetValue(route, out var path) || path.Operations?.TryGetValue(HttpMethod.Get, out var operation) != true || operation is null)
        {
            return;
        }
        UserContract.Describe(document, operation, permission, browser);
        operation.Parameters =
        [
            new OpenApiParameter { Name = ApplicationListQuery.SearchParameter, In = ParameterLocation.Query, Description = search,
                Schema = new OpenApiSchema { Type = JsonSchemaType.String, MaxLength = ApplicationListQuery.MaximumSearch } },
            Number(ApplicationListQuery.PageParameter, ApplicationListQuery.MaximumPage, 1),
            Number(ApplicationListQuery.SizeParameter, ApplicationListQuery.MaximumSize, ApplicationListQuery.DefaultSize)
        ];
        UserContract.CloseSchema(document, row);
        UserContract.CloseSchema(document, page);
    }

    /// <summary>Publishes the canonical positive paging limits and defaults used by the shared management parser.</summary>
    private static OpenApiParameter Number(string name, int maximum, int fallback) => new()
    {
        Name = name,
        In = ParameterLocation.Query,
        Schema = new OpenApiSchema
        {
            Type = JsonSchemaType.Integer,
            Format = IntegerFormat,
            Minimum = MinimumPage,
            Maximum = maximum.ToString(CultureInfo.InvariantCulture),
            Default = JsonValue.Create(fallback)
        }
    };
}
