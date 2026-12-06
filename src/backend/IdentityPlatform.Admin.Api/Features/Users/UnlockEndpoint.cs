using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reads and conditionally changes sign-in lockout for a selected ordinary account.</summary>
internal static class UnlockEndpoint
{
    /// <summary>Uses the original bearer and deadline for either a rollback-only read or one audited write.</summary>
    internal static Task HandleAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var intent = await AccountActionRequest.ReadAsync(http, id, UnlockUser.Suffix, Parse);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        try
        {
            var view = intent is null ? await UserProfileReader.ReadAsync(factory, identity, id, profile, clock,
                (db, actor, target, expiry, token) => UnlockTarget.ReadAsync(db, actor, target, expiry, clock, token), budget.Token, ApiReadResource.Unlock) :
                await WriteAsync(factory, identity, intent!, profile, clock, budget);
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, StatusCodes.Status200OK, view.Version, budget, () => view.Details.ExpiresAt > clock.GetUtcNow());
        }
        catch (UserProfileRejected rejected) { throw new ApplicationHttpRejected(UserProfileEndpoint.Status(rejected.Failure)); }
    }, UnlockProblems.Title);

    /// <summary>Checks the closed confirmation before authorizing the operation.</summary>
    private static UnlockIntent Parse(string id, byte[] bytes, string version)
    {
        var input = ApplicationJson.Parse<UnlockUser>(bytes);
        return input.Confirmed ? new(id, input, version) : throw new InvalidDataException();
    }

    /// <summary>Applies the shortest authority lifetime after the native transaction completes.</summary>
    private static async Task<UnlockView> WriteAsync(IServiceScopeFactory factory, ApiIdentity identity, UnlockIntent intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var (view, expires) = await UserProfileOperation.ExecuteAsync<UnlockIntent, UnlockView>(factory, identity, intent, profile, clock, budget, UnlockWriter.StageAsync);
        return view with
        {
            Details = view.Details with
            {
                ExpiresAt = expires
            }
        };
    }
}
