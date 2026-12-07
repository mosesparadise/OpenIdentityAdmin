using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reviews current deployment-defined attributes and assigns a selected pair to an ordinary account.</summary>
internal static class ClaimEndpoint
{
    /// <summary>Checks current account-management authority before returning the finite projection and its concurrency version.</summary>
    internal static Task HandleAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var intent = await AccountActionRequest.ReadAsync(http, id, UserClaimAssignments.Suffix, Parse);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        var config = http.RequestServices.GetRequiredService<IConfiguration>();
        try
        {
            var view = intent is null ? await UserProfileReader.ReadAsync(factory, identity, id, profile, clock,
                (db, actor, target, expiry, token) => ClaimTarget.ReadAsync(db, actor, target, expiry, ClaimCatalogue.Read(config), token), budget.Token) :
                await WriteAsync(factory, identity, intent, profile, clock, budget, config);
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, StatusCodes.Status200OK, view.Version, budget,
                () =>
                {
                    ClaimCatalogue.RequireCurrent(config, view.Details.Options);
                    return view.Details.DecisionExpiresAtUtc > clock.GetUtcNow();
                });
        }
        catch (UserProfileRejected rejected) { throw new ApplicationHttpRejected(UserProfileEndpoint.Status(rejected.Failure)); }
    }, ClaimProblems.Title);

    /// <summary>Admits a bounded pair on the exact reviewed route before obtaining the mutation lease.</summary>
    private static ClaimIntent Parse(string id, byte[] bytes, string version)
    {
        var input = ApplicationJson.Parse<AssignUserClaim>(bytes);
        return input.IsValid() ? new(id, input, version) : throw new InvalidDataException();
    }

    /// <summary>Uses the original authority deadline through commit and publication of the new current version.</summary>
    private static async Task<ClaimView> WriteAsync(IServiceScopeFactory factory, ApiIdentity identity, ClaimIntent intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget, IConfiguration config)
    {
        var (view, expires) = await UserProfileOperation.ExecuteAsync<ClaimIntent, ClaimView>(factory, identity, intent, profile, clock, budget,
            ClaimWriter.StageAsync, staged => ClaimCatalogue.RequireCurrent(config, staged.Details.Options));
        return view with
        {
            Details = view.Details with
            {
                DecisionExpiresAtUtc = expires
            }
        };
    }
}
