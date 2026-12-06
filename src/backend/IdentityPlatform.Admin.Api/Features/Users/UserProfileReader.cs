using IdentityPlatform.Admin.Api.Features.Applications;
using IdentityPlatform.Admin.Api.Features.Authentication;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Features.Identity.Factors;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Persistence;

namespace IdentityPlatform.Admin.Api.Features.Users;

/// <summary>Reads account data under the selected operation’s current grant and the same rollback-only locks as the administrator directory.</summary>
internal static class UserProfileReader
{
    /// <summary>Checks enrollment, bootstrap and reserved membership before returning profile fields or a native version.</summary>
    internal static async Task<T> ReadAsync<T>(IServiceScopeFactory factory, ApiIdentity identity, string id,
        ApiResourceProfile profile, TimeProvider clock,
        Func<PlatformDbContext, string, string, DateTimeOffset, CancellationToken, Task<T>> read, CancellationToken token, ApiReadResource resource = ApiReadResource.UserProfile)
    {
        await using var scope = factory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var database = services.GetRequiredService<PlatformDbContext>();
        await using var transaction = await CeremonyTransaction.OpenApiReadAsync(database, services.GetRequiredService<NativeOperation>(), identity.Subject, token);
        await services.GetRequiredService<ProtocolStorageSelection>().SelectApiReadAsync(transaction, database, identity.Subject);
        var access = await ApiCurrentAccess.ReadAsync(services, database, transaction, identity, profile.Callback, clock, resource);
        if (access.Status != StatusCodes.Status200OK)
        {
            throw new ApplicationHttpRejected(access.Status);
        }
        var expiry = await ApiCurrentAccess.ExpiryAsync(services, identity, access.SourceExpiry, clock, transaction.Token);
        var view = await read(database, identity.Subject, id, expiry, transaction.Token);
        transaction.RequireApiRead(database, identity.Subject);
        return view;
    }
}
