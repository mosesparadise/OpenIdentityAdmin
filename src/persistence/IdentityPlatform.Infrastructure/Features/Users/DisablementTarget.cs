using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Reads an ordinary human target and binds its status to a disablement-specific validator.</summary>
internal static class DisablementTarget
{
    private const string VersionDomain = "user-disable-v1";

    /// <summary>Returns only a bounded display identity and status after verifying protected-account invariants.</summary>
    internal static async Task<DisablementView> ReadAsync(PlatformDbContext database, string actor, string id, DateTimeOffset expires, CancellationToken token)
    {
        await UserProfileTarget.RequireOrdinaryAsync(database, actor, id, token);
        if (MachineClientRules.IsMachineSubject(id))
        {
            throw new UserProfileRejected(UserProfileFailure.Conflict);
        }
        var row = await database.Users.AsNoTracking().Where(user => user.Id == id)
            .Select(user => new { user.Id, user.UserName, user.IsEnabled, user.ConcurrencyStamp }).SingleOrDefaultAsync(token);
        if (row is null || row.Id != id)
        {
            throw new UserProfileRejected(UserProfileFailure.Missing);
        }
        var details = new AccountStatus(id, row.UserName!, row.IsEnabled, expires);
        if (!details.IsValid(id) || string.IsNullOrEmpty(row.ConcurrencyStamp))
        {
            throw new InvalidDataException();
        }
        var version = UserProfileVersion.Create(VersionDomain, JsonSerializer.Serialize(row));
        return new(details, version);
    }
}

/// <summary>Contains the public status and a separate action-specific strong validator.</summary>
internal sealed record DisablementView(AccountStatus Details, string Version);

/// <summary>Binds the reviewed target, reason and precondition to one transaction.</summary>
internal sealed record DisablementIntent(string Id, DisableUser Input, string Version);
