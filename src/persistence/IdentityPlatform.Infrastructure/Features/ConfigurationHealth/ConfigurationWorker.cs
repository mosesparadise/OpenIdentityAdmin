using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace IdentityPlatform.Infrastructure.Features.ConfigurationHealth;

/// <summary>Walk the policy primary key with a process-local cursor. Durable schedules and revisions coordinate all replicas.</summary>
internal sealed class ConfigurationWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ConfigurationWorker> logger) : BackgroundService
{
    private const int PageSeconds = 30, BusySeconds = 5, IdleSeconds = 60;
    private const string Unavailable = "Configuration evaluation incomplete. Check schema readiness and durable job status.";
    private static readonly Action<ILogger, Exception?> Warn = LoggerMessage.Define(LogLevel.Warning, new EventId(2160, nameof(Unavailable)), Unavailable);
    private string? after;

    /// <summary>Allow one bounded page at a time. Back off after a complete sweep or unavailable database.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var busy = await PollAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(busy ? BusySeconds : IdleSeconds), clock, stoppingToken);
        }
    }

    /// <summary>Move past each attempted record even if it fails. Cancellation disposes any open transaction and leaves the retry reservation.</summary>
    internal async Task<bool> PollAsync(CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(PageSeconds));
        try
        {
            var page = await ReadAsync(deadline.Token);
            foreach (var row in page)
            {
                deadline.Token.ThrowIfCancellationRequested();
                after = row.Id;
                var now = clock.GetUtcNow().ToUnixTimeSeconds();
                if (row.Retired ? row.DueAt is not null : row.DueAt is null || row.DueAt <= now)
                {
                    await AttemptAsync(row.Id, now, deadline.Token);
                }
            }
            if (page.Length == ConfigurationReport.PageSize)
            {
                return true;
            }
            after = null;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is not OutOfMemoryException) { Warn(logger, null); }
        return false;
    }

    /// <summary>Validate schema history once per page. Discover unscheduled applications without a migration backfill or a full queue scan.</summary>
    private async Task<Candidate[]> ReadAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<PlatformDbContext>();
        var readiness = new SchemaReadinessCheck<PlatformDbContext>(services, SchemaCatalog.Platform(db.GetDatabaseProvider()));
        var result = await readiness.CheckHealthAsync(new HealthCheckContext(), token);
        token.ThrowIfCancellationRequested();
        if (result.Status != HealthStatus.Healthy)
        {
            throw new InvalidOperationException();
        }
        var source = db.Set<ApplicationPolicy>().AsNoTracking();
        if (after is not null)
        {
            source = source.Where(row => row.ApplicationId.CompareTo(after) > 0);
        }
        return await source.OrderBy(row => row.ApplicationId).Take(ConfigurationReport.PageSize)
            .Select(row => new Candidate(row.ApplicationId, row.Retired, db.Set<ConfigurationJob>()
                .Where(job => job.ApplicationId == row.ApplicationId).Select(job => (long?)job.DueAt).SingleOrDefault()))
            .ToArrayAsync(token);
    }

    /// <summary>Use separate contexts for claim and evaluation. Never log a provider exception, identifier or rule input.</summary>
    private async Task AttemptAsync(string id, long now, CancellationToken token)
    {
        try
        {
            await using var claim = scopes.CreateAsyncScope();
            var lease = await ConfigurationEvaluation.ClaimAsync(claim.ServiceProvider.GetRequiredService<PlatformDbContext>(), id, now, token);
            if (lease is null)
            {
                return;
            }
            await using var evaluation = scopes.CreateAsyncScope();
            if (!await ConfigurationEvaluation.RunAsync(evaluation.ServiceProvider.GetRequiredService<PlatformDbContext>(), lease, clock, token))
            {
                Warn(logger, null);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is not OutOfMemoryException) { Warn(logger, null); }
    }

    private sealed record Candidate(string Id, bool Retired, long? DueAt);
}
