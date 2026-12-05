using System.Text.Json;
using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Roles;
using IdentityPlatform.Infrastructure.Features.Roles;

namespace IdentityPlatform.Admin.Api.Features.Roles;

/// <summary>Admits a single role name on the fixed management collection and returns a finite creation receipt.</summary>
internal static class RoleCreationEndpoint
{
    private const string Invalid = "Invalid custom role name or request.";
    private const string SignIn = "Sign in required.";
    private const string Forbidden = "Role creation requires current authority and recent MFA.";
    private const string Conflict = "The role name or catalogue capacity conflicts with this request.";
    private const string Unavailable = "Role creation could not be confirmed. Check the directory before resubmitting.";

    /// <summary>Authenticates the original bearer before invoking the owned role mutation.</summary>
    internal static Task HandleAsync(HttpContext http) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var input = await InputAsync(http);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        try
        {
            var result = await RoleCreationOperation.ExecuteAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(),
                identity, input, http.RequestServices.GetRequiredService<ApiResourceProfile>(), clock, budget);
            await ApplicationHttpBoundary.PublishAsync(http, result, StatusCodes.Status201Created, null, budget, () => result.ExpiresAt > clock.GetUtcNow());
        }
        catch (RoleCreationConflict) { throw new ApplicationHttpRejected(StatusCodes.Status409Conflict); }
        catch (InvalidRoleName) { throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest); }
    }, Title);

    /// <summary>Rejects unknown fields, ambiguous payloads and unrepresentable custom names.</summary>
    private static async Task<RoleCreation> InputAsync(HttpContext http)
    {
        try
        {
            var (bytes, _) = await ApplicationMutationInput.ReadAsync(http, RoleDirectoryRules.ApiPath, HttpMethods.Post, precondition: false);
            var input = ApplicationJson.Parse<RoleCreation>(bytes);
            return input.IsValid() ? input : throw new InvalidDataException();
        }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException)
        {
            throw new ApplicationHttpRejected(StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>Exposes static outcomes without role names or database details.</summary>
    private static string Title(int status) => status switch
    {
        StatusCodes.Status400BadRequest => Invalid,
        StatusCodes.Status401Unauthorized => SignIn,
        StatusCodes.Status403Forbidden => Forbidden,
        StatusCodes.Status409Conflict => Conflict,
        _ => Unavailable
    };
}
