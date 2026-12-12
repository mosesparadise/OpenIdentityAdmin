using System.Net.Mail;
using System.Security.Cryptography;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Worker.Features.Recovery;

/// <summary>Claims and delivers a bounded recovery notification without keeping a database transaction open over SMTP.</summary>
internal sealed class RecoveryMailWorker(IServiceScopeFactory scopes, RecoveryMail mail, TimeProvider clock,
    ILogger<RecoveryMailWorker> logger, SelfServiceResetPolicy? policy = null) : BackgroundService
{
    private const int PollSeconds = 2, LeaseSeconds = 45, SendSeconds = 15;
    private static readonly Action<ILogger, Exception?> DispatchFailure = LoggerMessage.Define(LogLevel.Warning, new EventId(1, nameof(DispatchFailure)), Failure);
    private const string Failure = "Recovery mail dispatch could not be confirmed.";

    /// <summary>Polls the durable queue with a separate scope per claim and sanitized transport-failure diagnostics.</summary>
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
            catch (Exception) { DispatchFailure(logger, null); }
            await Task.Delay(TimeSpan.FromSeconds(PollSeconds), clock, stoppingToken);
        }
    }

    /// <summary>Persists the verifier and lease before delivery, then acknowledges only the claimed generation.</summary>
    internal async Task<bool> DispatchAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var enabled = policy is not null;
        var row = await db.Set<RecoveryRequest>().Where(item => (enabled || !item.SelfService) && !item.Delivered && !item.Consumed && item.ExpiresAt > now &&
            item.Attempts < RecoveryRequest.MaximumDeliveries && item.NextAttemptAt <= now)
            .OrderBy(item => item.NextAttemptAt).ThenBy(item => item.Id).FirstOrDefaultAsync(token);
        if (row is null)
        {
            return false;
        }
        var secret = mail.Token(row);
        try
        {
            var recipient = await ClaimAsync(db, row, secret, now, token);
            if (recipient is not null && row.ExpiresAt > clock.GetUtcNow().ToUnixTimeSeconds())
            {
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(SendSeconds));
                await mail.SendAsync(row, recipient, secret, deadline.Token);
                row.Delivered = true;
                row.Revision = Guid.NewGuid();
                await db.SaveChangesAsync(token);
            }
            return true;
        }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    /// <summary>Rechecks the exact native destination, restrictions and verifier and rejects stale or rekeyed work.</summary>
    private async Task<MailAddress?> ClaimAsync(PlatformDbContext db, RecoveryRequest row, byte[] secret, long now, CancellationToken token)
    {
        var digest = Convert.ToHexString(SHA256.HashData(secret));
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(item => item.Id == row.UserId, token);
        var valid = user is not null && await row.MatchesAsync(db, user, policy, token) &&
            (row.Verifier is null || row.Verifier == digest);
        MailAddress? recipient = null;
        if (valid && MailAddress.TryCreate(user!.Email, out recipient) && recipient.Address == user.Email)
        {
            try
            {
                await UnlockTarget.RequireAsync(db, string.Empty, row.UserId, token);
            }
            catch (UserProfileRejected) { recipient = null; }
        }
        else
        {
            recipient = null;
        }
        row.Verifier = recipient is null ? null : digest;
        row.Consumed = recipient is null;
        row.NextAttemptAt = checked(now + LeaseSeconds);
        row.Attempts++;
        row.Revision = Guid.NewGuid();
        await db.SaveChangesAsync(token);
        return recipient;
    }
}
