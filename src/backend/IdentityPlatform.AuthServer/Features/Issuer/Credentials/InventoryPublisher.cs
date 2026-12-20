using IdentityPlatform.Infrastructure.Features.Protection;

namespace IdentityPlatform.AuthServer.Features.Issuer.Credentials;

/// <summary>Refresh a public report only after host startup. Never block issuance on reporting storage.</summary>
internal sealed class InventoryPublisher(string directory, IssuerCredentials credentials, IHostApplicationLifetime lifetime,
    ILogger<InventoryPublisher> logger) : BackgroundService
{
    private static readonly TimeSpan Refresh = TimeSpan.FromMinutes(5);
    private const string Failure = "Issuer inventory publication unavailable.";
    private const int PublicationFailed = 7201;
    private static readonly Action<ILogger, Exception?> ReportFailure = LoggerMessage.Define(LogLevel.Warning, new EventId(PublicationFailed), Failure);

    /// <summary>One-shot initialization does not start hosted services. Stop before credentials are disposed.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        await started.Task.WaitAsync(stoppingToken);
        using var timer = new PeriodicTimer(Refresh);
        while (!stoppingToken.IsCancellationRequested)
        {
            Publish();
            if (!await timer.WaitForNextTickAsync(stoppingToken))
            {
                break;
            }
        }
    }

    /// <summary>Keep the prior generation until expiry and emit only a fixed failure category.</summary>
    internal bool Publish()
    {
        try
        {
            InventoryFile.Publish(directory, credentials.Issuer, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), IssuerInventory.Project(credentials));
            return true;
        }
        catch (Exception error) when (DataProtection.IssuerProtectionRegistration.IsConfigurationFailure(error))
        {
            ReportFailure(logger, null);
            return false;
        }
    }
}
