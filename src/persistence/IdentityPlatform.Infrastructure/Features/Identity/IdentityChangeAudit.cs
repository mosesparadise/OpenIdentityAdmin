using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Identity;

/// <summary>Stages and independently verifies one finite account audit without storing profile fields or credentials.</summary>
internal static class IdentityChangeAudit
{
    private const string User = "User";
    private const string Accepted = "Accepted";

    /// <summary>Requires the original fixed intent in storage, even if an interceptor changed or suppressed a save.</summary>
    internal static async Task SaveAsync(PlatformDbContext database, string actor, string subject, string targetType, string action, Guid correlation,
        long occurredAt, CancellationToken token, string actorType = User)
    {
        var id = Guid.NewGuid();
        database.Add(new SecurityAuditIntent
        {
            Id = id,
            Event = action,
            ActorType = actorType,
            ActorId = actor,
            TargetType = targetType,
            TargetId = subject,
            Outcome = Accepted,
            CorrelationId = correlation,
            OccurredAt = occurredAt
        });
        await database.SaveChangesAsync(token);
        var audit = await database.Set<SecurityAuditIntent>().AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, token);
        if (audit is null || audit.Event != action || audit.ActorType != actorType || audit.ActorId != actor || audit.TargetType != targetType ||
            audit.TargetId != subject || audit.Outcome != Accepted || audit.CorrelationId != correlation || audit.OccurredAt != occurredAt ||
            audit.RelatedCorrelationId is not null)
        {
            throw new InvalidDataException();
        }
    }
}
