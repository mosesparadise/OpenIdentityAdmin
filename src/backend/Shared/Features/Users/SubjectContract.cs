using System.Text.Json.Nodes;
using IdentityPlatform.Core.Features.Access;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Management.Features.ApplicationGrants;
using Microsoft.OpenApi;

namespace IdentityPlatform.Management.Features.Users;

/// <summary>Publish the exact decision, recovery and idempotency contract on both authenticated management surfaces.</summary>
internal static class SubjectContract
{
    private const string Permissions = "x-required-permissions";
    private const string Count = "grantCount", Processed = "processed", Total = "total", Zero = "0";
    private const string Review = "Supply exactly one user or jobId. Review all current managed grants or read committed job progress.";
    private const string Decision = "Confirm the reviewed version to suspend preapproval and revoke that snapshot. To resume a stopped job supply resumeJobId and its job version. Reuse the key only for the identical decision.";
    private const string Reason = "reason", Confirmed = "confirmed", State = "state", Failure = "failure";

    /// <summary>Require a distinct UUID for each decision and browser proof on the cookie surface only.</summary>
    internal static void Apply(OpenApiDocument document, bool browser, string proof)
    {
        var path = (browser ? AccessRoutes.Browser : AccessRoutes.Api) + SubjectQuery.Route;
        if (!document.Paths.TryGetValue(path, out var item) || item.Operations is not { } methods)
        {
            return;
        }
        if (methods.TryGetValue(HttpMethod.Get, out var get))
        {
            UserContract.Describe(document, get, AccessRoutes.GrantRead, browser);
            get.Description = Review;
            get.Parameters = [UserDirectoryContract.Field(SubjectQuery.User),
                new OpenApiParameter { Name = SubjectQuery.Job, In = ParameterLocation.Query, Schema = GrantContract.Key() }];
        }
        if (methods.TryGetValue(HttpMethod.Post, out var post))
        {
            UserContract.Describe(document, post, AccessRoutes.Withdraw, browser);
            post.Description = Decision;
            post.Extensions![Permissions] = new JsonNodeExtension(new JsonArray(AccessRoutes.Withdraw, AccessRoutes.GrantRead));
            post.Parameters = [new OpenApiParameter { Name = GrantRevocationRules.KeyHeader, In = ParameterLocation.Header, Required = true, Schema = GrantContract.Key() }];
            UserProfileContract.Mutation(post, HttpMethod.Post, browser, proof);
            UserContract.CloseSchema(document, nameof(SubjectRevocation));
            if (document.Components?.Schemas?[nameof(SubjectRevocation)] is OpenApiSchema { Properties: { } fields })
            {
                ((OpenApiSchema)fields[Reason]).Enum = [JsonValue.Create(RevokeAccess.Request), JsonValue.Create(RevokeAccess.Security)];
                ((OpenApiSchema)fields[Confirmed]).Enum = [JsonValue.Create(true)];
            }
        }
        Progress(document);
    }

    /// <summary>Only numeric counters are admitted on the wire.</summary>
    private static OpenApiSchema Counter() => new()
    {
        Type = JsonSchemaType.Integer,
        Minimum = Zero,
        Maximum = SubjectQuery.MaximumGrants.ToString(System.Globalization.CultureInfo.InvariantCulture)
    };

    /// <summary>Keep both progress representations finite and closed.</summary>
    private static void Progress(OpenApiDocument document)
    {
        UserContract.CloseSchema(document, nameof(SubjectReview));
        if (document.Components?.Schemas?[nameof(SubjectReview)] is OpenApiSchema { Properties: { } review })
        {
            review[Count] = Counter();
        }
        UserContract.CloseSchema(document, nameof(SubjectProgress));
        if (document.Components?.Schemas?[nameof(SubjectProgress)] is OpenApiSchema { Properties: { } progress })
        {
            progress[Processed] = Counter();
            progress[Total] = Counter();
            ((OpenApiSchema)progress[State]).Enum = [JsonValue.Create(SubjectQuery.Queued), JsonValue.Create(SubjectQuery.Processing),
                JsonValue.Create(SubjectQuery.Stopped), JsonValue.Create(SubjectQuery.Completed)];
            ((OpenApiSchema)progress[Failure]).Enum = [JsonValue.Create(SubjectQuery.None), JsonValue.Create(SubjectQuery.Authority),
                JsonValue.Create(SubjectQuery.Storage), JsonValue.Create(SubjectQuery.Clock), JsonValue.Create(SubjectQuery.Target)];
        }
    }
}
