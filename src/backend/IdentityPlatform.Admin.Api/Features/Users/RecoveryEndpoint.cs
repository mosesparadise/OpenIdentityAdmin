using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Users;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reviews the selected ordinary account and conditionally requests a recovery notification.</summary>
internal static class RecoveryEndpoint
{
    /// <summary>Uses the original bearer and deadline for either a rollback-only read or one audited write.</summary>
    internal static Task HandleAsync(HttpContext http, string id) => ApplicationHttpBoundary.RunAsync(http, async (budget, clock) =>
    {
        var intent = await AccountActionRequest.ReadAsync(http, id, RequestUserRecovery.Suffix, Parse);
        var identity = await ApplicationHttpBoundary.AuthenticateAsync(http, budget, clock);
        if (!http.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>(RequestUserRecovery.EnabledSetting))
        {
            throw new ApplicationHttpRejected(StatusCodes.Status503ServiceUnavailable);
        }
        var factory = http.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var profile = http.RequestServices.GetRequiredService<ApiResourceProfile>();
        try
        {
            var view = intent is null ? await UserProfileReader.ReadAsync(factory, identity, id, profile, clock,
                RecoveryAdmission.ReadAsync, budget.Token, ApiReadResource.Recovery) :
                await WriteAsync(factory, identity, intent!, profile, clock, budget);
            await ApplicationHttpBoundary.PublishAsync(http, view.Details, StatusCodes.Status200OK, view.Version, budget, () => view.Details.ExpiresAt > clock.GetUtcNow());
        }
        catch (UserProfileRejected rejected) { throw new ApplicationHttpRejected(UserProfileEndpoint.Status(rejected.Failure)); }
    }, RecoveryProblems.Title);

    /// <summary>Checks the closed confirmation before authorizing the operation.</summary>
    private static RecoveryIntent Parse(string id, byte[] bytes, string version)
    {
        var input = ApplicationJson.Parse<RequestUserRecovery>(bytes);
        return input.Confirmed ? new(id, input, version) : throw new InvalidDataException();
    }

    /// <summary>Applies the shortest authority lifetime after the native transaction completes.</summary>
    private static async Task<RecoveryView> WriteAsync(IServiceScopeFactory factory, ApiIdentity identity, RecoveryIntent intent,
        ApiResourceProfile profile, TimeProvider clock, ApplicationReadBudget budget)
    {
        var (view, expires) = await UserProfileOperation.ExecuteAsync<RecoveryIntent, RecoveryView>(factory, identity, intent, profile, clock, budget, RecoveryAdmission.StageAsync);
        return view with
        {
            Details = view.Details with
            {
                ExpiresAt = expires
            }
        };
    }
}
