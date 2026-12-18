using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.AuditRetention;

/// <summary>Only mutually exclusive aggregate counts leave the planner. Candidates require further review before any cleanup.</summary>
internal sealed record JournalEstimate(int Examined, bool HasMore, int MissingHandoff, int PendingHandoff,
    int Referenced, int ReviewRequired, int Candidates);

/// <summary>Use the same UTC second as the exclusive age boundary across both physical timestamp encodings.</summary>
internal sealed record RetentionReport(DateTimeOffset ObservedUtc, int Days, DateTimeOffset CutoffUtc,
    JournalEstimate Platform, JournalEstimate Browser, JournalEstimate Ticket)
{
    public bool DryRun { get; } = true;

    /// <summary>Collect all three bounded samples before checking references across the full retention horizon.</summary>
    internal static async Task<RetentionReport> ReadAsync(PlatformDbContext platform, AdminSessionDbContext sessions,
        int days, TimeProvider clock, CancellationToken token)
    {
        var observed = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds());
        var cutoff = observed.AddDays(-days);
        var intents = await AuditWindow.PlatformAsync(platform, cutoff.ToUnixTimeSeconds(), token);
        var browsers = await AuditWindow.BrowserAsync(sessions, cutoff.UtcTicks, token);
        var tickets = await AuditWindow.TicketsAsync(sessions, cutoff.UtcTicks, token);
        var keys = intents.Concat(browsers).Concat(tickets).Select(row => row.Correlation).Distinct().ToArray();
        var held = await CorrelationHolds.ReadAsync(platform, sessions, keys, token);
        var now = observed.ToUnixTimeSeconds();
        return new(observed, days, cutoff,
            await EstimateAsync(platform, AuditJournal.Platform, intents, held, now, token),
            await EstimateAsync(sessions, AuditJournal.Browser, browsers, held, now, token),
            await EstimateAsync(sessions, AuditJournal.Ticket, tickets, held, now, token));
    }

    /// <summary>Partition receipts even for identical event keys. Missing and pending always take precedence over reference checks.</summary>
    private static async Task<JournalEstimate> EstimateAsync(DbContext db, AuditJournal journal, AuditKey[] window,
        HashSet<Guid> held, long now, CancellationToken token)
    {
        var ids = window.Take(AuditWindow.Limit).Select(row => row.Id).ToArray();
        var receipts = await db.Set<AuditDispatch>()
            .Where(row => row.Journal == journal && ids.Contains(row.EventId))
            .Select(row => new { row.EventId, row.DeliveredAt, row.DueAt })
            .ToDictionaryAsync(row => row.EventId, token);
        int missing = 0, pending = 0, linked = 0, review = 0, candidates = 0;
        foreach (var row in window.Take(AuditWindow.Limit))
        {
            if (!receipts.TryGetValue(row.Id, out var receipt))
            {
                missing++;
            }
            else if (receipt.DueAt is not null || receipt.DeliveredAt is null)
            {
                pending++;
            }
            else if (row.Referenced || held.Contains(row.Correlation))
            {
                linked++;
            }
            else if (row.Review || row.Id == Guid.Empty || row.Correlation == Guid.Empty || receipt.DeliveredAt < 0 || receipt.DeliveredAt > now)
            {
                review++;
            }
            else
            {
                candidates++;
            }
        }
        return new(ids.Length, window.Length > ids.Length, missing, pending, linked, review, candidates);
    }
}
