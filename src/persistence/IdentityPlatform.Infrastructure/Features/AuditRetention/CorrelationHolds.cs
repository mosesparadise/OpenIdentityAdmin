using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.BrowserCompletion;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditRetention;

/// <summary>Look beyond the sampled dates and across store boundaries for retained evidence without disclosing correlation keys.</summary>
internal static class CorrelationHolds
{
    /// <summary>Collect only the matching distinct keys. A workflow, incoming link or second event protects the whole correlation.</summary>
    internal static async Task<HashSet<Guid>> ReadAsync(PlatformDbContext platform, AdminSessionDbContext sessions,
        Guid[] keys, CancellationToken token)
    {
        var held = new HashSet<Guid>();
        if (keys.Length == 0)
        {
            return held;
        }
        var intents = platform.Set<SecurityAuditIntent>();
        var browsers = sessions.Set<BrowserSessionAudit>();
        IQueryable<Guid>[] sources =
        [
            intents.Where(row => row.RelatedCorrelationId != null).Select(row => row.RelatedCorrelationId!.Value),
            browsers.Where(row => row.RelatedCorrelationId != null).Select(row => row.RelatedCorrelationId!.Value),
            platform.Set<RegistrationRequest>().Select(row => row.Id),
            platform.Set<RecoveryRequest>().Select(row => row.Id),
            platform.Set<AccountDeletionJob>().Select(row => row.Id),
            platform.Set<AdministratorBootstrapReceipt>().Select(row => row.OperationId),
            platform.Set<IssuerContinuation>().Select(row => row.CorrelationId),
            platform.Set<ManagedLoginInteraction>().Select(row => row.CorrelationId),
            platform.Set<OfflineSession>().Select(row => row.CorrelationId),
            sessions.Set<BrowserContext>().Select(row => row.CorrelationId),
            sessions.Set<BrowserLoginIntent>().Select(row => row.CorrelationId),
            sessions.Set<BrowserLogoutContinuation>().Select(row => row.CorrelationId)
        ];
        foreach (var source in sources)
        {
            held.UnionWith(await source.Where(id => keys.Contains(id)).Distinct().ToArrayAsync(token));
        }
        var seen = new HashSet<Guid>();
        await MatchAsync(intents.Select(row => row.CorrelationId), keys, seen, held, token);
        await MatchAsync(browsers.Select(row => row.CorrelationId), keys, seen, held, token);
        await MatchAsync(sessions.Set<AdminSessionAudit>().Select(row => row.CorrelationId), keys, seen, held, token);
        held.UnionWith(keys.Except(seen));
        return held;
    }

    /// <summary>Count matching keys in each store so duplicates outside the window cannot look like isolated events.</summary>
    private static async Task MatchAsync(IQueryable<Guid> source, Guid[] keys, HashSet<Guid> seen, HashSet<Guid> held,
        CancellationToken token)
    {
        var groups = await source.Where(id => keys.Contains(id)).GroupBy(id => id)
            .Select(group => new { Id = group.Key, Count = group.LongCount() }).ToArrayAsync(token);
        foreach (var group in groups)
        {
            if (!seen.Add(group.Id) || group.Count > 1)
            {
                held.Add(group.Id);
            }
        }
    }
}
