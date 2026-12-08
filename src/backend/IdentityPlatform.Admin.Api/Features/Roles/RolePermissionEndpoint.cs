using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Roles;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Publishes a specialist grant review or admits one conditional selection for confirmation at the issuer.</summary>
internal static class RolePermissionEndpoint
{
    private const string Separator = "/";
    private const string Invalid = "Invalid role permission request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "Role permission access is forbidden.";
    private const string Missing = "Editable role not found.";
    private const string Conflict = "The change conflicts with the current role or pending requests.";
    private const string Precondition = "Reload the role permissions before submitting a change.";
    private const string Unavailable = "The role permission result is unavailable. Review the role before continuing.";

    /// <summary>Authenticates and verifies the two current grants before disclosing role existence, current grants or the reviewed version.</summary>
    internal static Task ReadAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var path = Path(id);
        if (http.Request.Headers.IfMatch.Count != 0)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        await ApiReadRequest.RequireReadAsync(http, path, collection: false, escapedSegment: true);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        try
        {
            var target = await ApiDirectoryRead.ProjectAsync(factory, identity, profile, clock, ApiReadResource.RolePermissions,
                (_, database, expiry, current) => RolePermissionTarget.ReadAsync(database, id, expiry, current), budget.Token);
            await ApplicationHttpBoundary.PublishAsync(http, target.Review, StatusCodes.Status200OK, target.ETag, budget, () => target.Review.ExpiresAt > clock.GetUtcNow());
        }
        catch (RolePermissionMissing) { throw new ApplicationHttpRejected(StatusCodes.Status404NotFound); }
    }, Title);

    /// <summary>Strictly admits one original ETag and a finite input before preparing the issuer command with the native bearer.</summary>
    internal static Task PrepareAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var path = Path(id);
        var input = await InputAsync(http, id, path);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        try
        {
            var pending = await RolePermissionOperation.PrepareAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), identity,
                input, http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
            await ApplicationHttpBoundary.PublishAsync(http, pending, StatusCodes.Status202Accepted, null, budget, () => pending.ExpiresAt > clock.GetUtcNow());
        }
        catch (RolePermissionMissing) { throw new ApplicationHttpRejected(StatusCodes.Status404NotFound); }
        catch (RolePermissionInvalid) { throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest); }
        catch (RolePermissionStale) { throw new ApplicationHttpRejected(StatusCodes.Status412PreconditionFailed); }
        catch (Exception error) when (error is RolePermissionConflict or RolePermissionCapacityException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status409Conflict);
        }
    }, Title);

    /// <summary>Requires a canonical native path segment and constructs the literal versioned resource before admission.</summary>
    private static string Path(string id) => RolePermissionRules.IsId(id) ? RoleDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(id) + RolePermissionRules.Suffix :
        throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);

    /// <summary>Rejects aliases, missing or repeated fields, extra selections and malformed strong preconditions.</summary>
    private static async Task<RolePermissionPreparation> InputAsync(HttpContext http, string id, string path)
    {
        try
        {
            var (bytes, version) = await ApplicationMutationInput.ReadAsync(http, path, HttpMethods.Put, true, UserProfileVersion.IsCanonical, escapedSegment: true);
            var change = ApplicationJson.Parse<RolePermissionChange>(bytes);
            return change.IsValid() ? new(id, change, version!) : throw new InvalidDataException();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Exposes only fixed outcomes, without forwarding native identities, exception messages or submitted values.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status404NotFound => Missing,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status412PreconditionFailed or StatusCodes.Status428PreconditionRequired => Precondition,
        _ => Unavailable
    };
}
