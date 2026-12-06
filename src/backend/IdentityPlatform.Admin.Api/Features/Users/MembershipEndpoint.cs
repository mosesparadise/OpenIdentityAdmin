using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reads and conditionally changes custom role memberships for a selected ordinary account.</summary>
internal static class MembershipEndpoint
{
    private const string Separator = "/";

    /// <summary>Uses the original bearer and deadline for either a rollback-only read or one audited write.</summary>
    internal static Task HandleAsync(HttpContext http, string id, bool remove) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (!UserProfileRules.IsId(id))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var path = UserDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(id) + UserRoleMemberships.Suffix +
            (remove ? UserRoleMemberships.RemovalSuffix : string.Empty);
        var read = HttpMethods.IsGet(http.Request.Method);
        MembershipIntent? intent = null;
        if (read)
        {
            if (http.Request.Headers.IfMatch.Count != 0)
            {
                throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
            }
            await ApiReadRequest.RequireReadAsync(http, path, collection: false, escapedSegment: true);
        }
        else
        {
            intent = await InputAsync(http, id, path, remove);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        try
        {
            var view = read ? await UserProfileReader.ReadAsync(factory, identity, id, profile, clock, MembershipTarget.ReadAsync, budget.Token) :
                await WriteAsync(factory, identity, intent!, profile, clock, budget);
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, StatusCodes.Status200OK, view.Version, budget, () => view.Details.ExpiresAt > clock.GetUtcNow());
        }
        catch (UserProfileRejected rejected) { throw new ApplicationHttpRejected(UserProfileEndpoint.Status(rejected.Failure)); }
    }, MembershipProblems.Title);

    /// <summary>Checks version, canonical path and complete JSON before touching native Identity.</summary>
    private static async Task<MembershipIntent> InputAsync(HttpContext http, string id, string path, bool remove)
    {
        try
        {
            var (bytes, version) = await ApplicationMutationInput.ReadAsync(http, path, HttpMethods.Post, true, UserProfileVersion.IsCanonical, escapedSegment: true);
            var input = ApplicationJson.Parse<RoleAssignment>(bytes);
            return input.IsValid() ? new(id, input, version!, remove) : throw new InvalidDataException();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Applies the shortest authority lifetime after the native transaction completes.</summary>
    private static async Task<MembershipView> WriteAsync(IServiceScopeFactory factory, ApiIdentity identity, MembershipIntent intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var (view, expires) = await UserProfileOperation.ExecuteAsync<MembershipIntent, MembershipView>(factory, identity, intent, profile, clock, budget, MembershipWriter.StageAsync);
        return view with
        {
            Details = view.Details with
            {
                ExpiresAt = expires
            }
        };
    }
}
