using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AccountRecovery;

/// <summary>Reviews an ordinary account and admits durable email work under the same protected transaction as its audit.</summary>
internal static class RecoveryAdmission
{
    private const string Domain = "user-recovery-v1", Event = "UserRecoveryRequested", User = "User";

    /// <summary>Returns a bounded observation of the reviewed account without disclosing its recovery destination or mail state.</summary>
    internal static async Task<RecoveryView> ReadAsync(PlatformDbContext db, string actor, string id, DateTimeOffset expiry, CancellationToken token)
    {
        await UnlockTarget.RequireAsync(db, actor, id, token);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, token);
        return Observe(user, id, expiry);
    }

    /// <summary>Revalidates the reviewed version and coalesces requests in the original interval. Profile changes invalidate outstanding mail.</summary>
    internal static ValueTask<RecoveryView> StageAsync(ProtocolStorageScope scope, RecoveryIntent intent, string actor,
        Guid correlation, DateTimeOffset expiry, CancellationToken token) => scope.Owner.RunAsync(async current =>
    {
        var db = (PlatformDbContext)scope.Owner.Database;
        await UnlockTarget.RequireAsync(db, actor, intent.Id, current);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == intent.Id, current);
        var request = await db.Set<RecoveryRequest>().SingleOrDefaultAsync(row => row.UserId == intent.Id, current);
        var view = Observe(user, intent.Id, expiry);
        if (!intent.Input.Confirmed || view.Version != intent.Version)
        {
            throw new UserProfileRejected(intent.Input.Confirmed ? UserProfileFailure.Stale : UserProfileFailure.Invalid);
        }
        var now = scope.Owner.Clock.GetUtcNow().ToUnixTimeSeconds();
        var binding = RecoveryRequest.Bind(user!, confirmAddress: false);
        if (request is not null && request.UserId != intent.Id)
        {
            throw new InvalidDataException();
        }
        if (request is { SelfService: true })
        {
            // An administrator takes precedence even if the worker has just acknowledged delivery.
            var prior = request.Id;
            db.Entry(request).State = EntityState.Detached;
            await db.Set<RecoveryRequest>().Where(row => row.Id == prior && row.UserId == intent.Id && row.SelfService)
                .ExecuteDeleteAsync(current);
            request = null;
        }
        if (request is not null && now < request.ExpiresAt && !(request.ConfirmAddress && request.Consumed && binding is not null))
        {
            return view;
        }
        if (request is null)
        {
            request = new RecoveryRequest { UserId = intent.Id, Binding = string.Empty };
            db.Add(request);
        }
        request.Begin(binding ?? string.Empty, confirmAddress: false, now);
        request.Consumed = binding is null;
        await IdentityChangeAudit.SaveAsync(db, actor, intent.Id, User, Event, correlation, now, current);
        return Observe(user, intent.Id, expiry);
    }, token, write: true);

    /// <summary>Builds an account-specific validator from the exact stored identity.</summary>
    private static RecoveryView Observe(PlatformUser? user, string id, DateTimeOffset expiry)
    {
        if (user is null || user.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var details = new AccountStatus(id, user.UserName!, user.IsEnabled, expiry);
        if (!details.IsValid(id) || string.IsNullOrEmpty(user.ConcurrencyStamp))
        {
            throw new InvalidDataException();
        }
        var version = UserProfileVersion.Create(Domain, System.Text.Json.JsonSerializer.Serialize(new
        {
            id,
            user.ConcurrencyStamp
        }));
        return new(details, version);
    }
}

/// <summary>Pairs the approved acknowledgement with its account-bound validator.</summary>
internal sealed record RecoveryView(AccountStatus Details, string Version);

/// <summary>Binds an explicit request to the exact account that the administrator reviewed.</summary>
internal sealed record RecoveryIntent(string Id, RequestUserRecovery Input, string Version);
