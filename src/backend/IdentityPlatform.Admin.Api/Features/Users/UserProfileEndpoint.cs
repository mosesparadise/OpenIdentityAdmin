using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Publishes versioned user profile reads and edits with strict framing and bounded current authority.</summary>
internal static class UserProfileEndpoint
{
    private const string Separator = "/";
    private const string Invalid = "Invalid user profile request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "User profile access is forbidden.";
    private const string Missing = "User not found.";
    private const string Conflict = "The request conflicts with the current user profile.";
    private const string Precondition = "Reload the user profile before submitting a change.";
    private const string Unavailable = "The user profile result is unavailable. Do not automatically resubmit.";

    /// <summary>Admits only the literal collection route and two editable fields when creating a native user.</summary>
    internal static Task CreateAsync(HttpContext http) => HandleAsync(http, null, read: false);

    /// <summary>Authorizes an exact, bodyless editor read with an opaque native subject binding.</summary>
    internal static Task ReadAsync(HttpContext http, string id) => HandleAsync(http, id, read: true);

    /// <summary>Requires a strong profile version on the exact resource before replacement.</summary>
    internal static Task UpdateAsync(HttpContext http, string id) => HandleAsync(http, id, read: false);

    /// <summary>Retains the original authorization and response budget until the safe body and ETag can be published.</summary>
    private static Task HandleAsync(HttpContext http, string? id, bool read) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        if (id is not null && !UserProfileRules.IsId(id))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
        var path = id is null ? UserDirectoryRules.ApiPath : UserDirectoryRules.ApiPath + Separator + Uri.EscapeDataString(id);
        UserProfileIntent? intent = null;
        if (read)
        {
            await ApiReadRequest.RequireReadAsync(http, path, collection: false, escapedSegment: true);
        }
        else
        {
            intent = await InputAsync(http, id, path);
        }
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        try
        {
            var view = read ? await UserProfileReader.ReadAsync(factory, identity, id!, profile, clock, UserProfileTarget.ReadAsync, budget.Token) :
                await WriteAsync(factory, identity, intent!, profile, clock, budget);
            var status = id is null ? StatusCodes.Status201Created : StatusCodes.Status200OK;
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, status, view.Version, budget, () => view.Details.ExpiresAt > clock.GetUtcNow());
        }
        catch (UserProfileRejected rejected) { throw new ApplicationHttpRejected(Status(rejected.Failure)); }
    }, Title);

    /// <summary>Bounds the resulting profile by the final authority recheck.</summary>
    private static async Task<UserProfileView> WriteAsync(IServiceScopeFactory factory, ApiIdentity identity, UserProfileIntent intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var (view, expires) = await UserProfileOperation.ExecuteAsync<UserProfileIntent, UserProfileView>(factory, identity, intent, profile, clock, budget, UserProfileWriter.StageAsync);
        return view with
        {
            Details = view.Details with
            {
                ExpiresAt = expires
            }
        };
    }

    /// <summary>Rejects unknown, duplicate, omitted and invalid fields before the native Identity operation starts.</summary>
    private static async Task<UserProfileIntent> InputAsync(HttpContext http, string? id, string path)
    {
        try
        {
            var (bytes, version) = await ApplicationMutationInput.ReadAsync(http, path, id is null ? HttpMethods.Post : HttpMethods.Put,
                precondition: id is not null, canonical: UserProfileVersion.IsCanonical, escapedSegment: id is not null);
            var input = ApplicationJson.Parse<UserProfileInput>(bytes);
            return UserProfileRules.IsValid(input) ? new(id, input, version) : throw new InvalidDataException();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Maps only declared domain denials without exposing private native identity values.</summary>
    internal static int Status(UserProfileFailure failure) => failure switch
    {
        UserProfileFailure.Invalid => StatusCodes.Status400BadRequest,
        UserProfileFailure.Missing => StatusCodes.Status404NotFound,
        UserProfileFailure.Conflict => StatusCodes.Status409Conflict,
        UserProfileFailure.Stale => StatusCodes.Status412PreconditionFailed,
        _ => StatusCodes.Status503ServiceUnavailable
    };

    /// <summary>Returns safe problem titles for the directory editor's finite outcomes.</summary>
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
