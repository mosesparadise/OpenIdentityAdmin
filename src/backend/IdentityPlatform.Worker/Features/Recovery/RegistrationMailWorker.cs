using System.Net.Mail;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Worker.Features.Recovery;

/// <summary>Claims a bounded registration delivery before sending through the validated issuer relay.</summary>
internal sealed class RegistrationMailWorker(IServiceScopeFactory scopes, RecoveryMail mail, RegistrationProtection protection,
    TimeProvider clock, ILogger<RegistrationMailWorker> logger) : BackgroundService
{
    private const int PollSeconds = 2, LeaseSeconds = 45, SendSeconds = 15;
    private static readonly Action<ILogger, Exception?> Failed = LoggerMessage.Define(LogLevel.Warning,
        new EventId(4101, nameof(Failed)), "Registration mail dispatch could not be confirmed.");

    /// <summary>Waits after an idle poll or failure without disclosing a recipient or transport exception.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await DispatchAsync(stoppingToken))
                {
                    continue;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { Failed(logger, null); }
            await Task.Delay(TimeSpan.FromSeconds(PollSeconds), clock, stoppingToken);
        }
    }

    /// <summary>Persists a concurrency-checked lease, then sends the original proof outside the database transaction.</summary>
    internal async Task<bool> DispatchAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var row = await db.Set<RegistrationRequest>()
            .Where(item => !item.Delivered && item.ExpiresAt > now && item.Attempts < RegistrationRequest.DeliveryLimit && item.NextAttempt <= now)
            .OrderBy(item => item.NextAttempt).ThenBy(item => item.Id).FirstOrDefaultAsync(token);
        if (row is null)
        {
            return false;
        }
        row.Attempts++;
        row.NextAttempt = checked(now + LeaseSeconds);
        row.Revision = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        var (address, proof) = protection.Open(row);
        if (row.ExpiresAt > clock.GetUtcNow().ToUnixTimeSeconds())
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(SendSeconds));
            await mail.SendRegistrationAsync(new MailAddress(address), row.Id, proof, deadline.Token);
            row.Delivered = true;
            row.Revision = Guid.NewGuid();
            await db.SaveChangesAsync(token);
        }
        return true;
    }
}
