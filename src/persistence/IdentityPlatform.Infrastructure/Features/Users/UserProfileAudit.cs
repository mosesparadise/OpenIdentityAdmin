using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Stages and independently verifies one finite account audit without storing profile fields or credentials.</summary>
internal static class UserProfileAudit
{
    private const string User = "User";
    private const string Accepted = "Accepted";
    private const string Created = "UserCreated";
    private const string Updated = "UserProfileUpdated";

    /// <summary>Requires the original fixed intent in storage, even if an interceptor changed or suppressed a save.</summary>
    internal static async Task SaveAsync(PlatformDbContext database, string actor, string subject, bool creating, Guid correlation,
        long occurredAt, CancellationToken token)
    {
        var id = Guid.NewGuid();
        var action = creating ? Created : Updated;
        database.Add(new SecurityAuditIntent
        {
            Id = id,
            Event = action,
            ActorType = User,
            ActorId = actor,
            TargetType = User,
            TargetId = subject,
            Outcome = Accepted,
            CorrelationId = correlation,
            OccurredAt = occurredAt
        });
        await database.SaveChangesAsync(token);
        var audit = await database.Set<SecurityAuditIntent>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, token);
        if (audit is null || audit.Event != action || audit.ActorType != User || audit.ActorId != actor || audit.TargetType != User ||
            audit.TargetId != subject || audit.Outcome != Accepted || audit.CorrelationId != correlation || audit.OccurredAt != occurredAt ||
            audit.RelatedCorrelationId is not null)
        {
            throw new InvalidDataException();
        }
    }
}
