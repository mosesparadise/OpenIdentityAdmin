using System.Globalization;
using System.Text.Json;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.AuditRetention;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Migrator.Features.AuditRetention;

/// <summary>One bounded read-only command. Emit a complete aggregate document only after both schemas and all reads succeed.</summary>
internal static class Setup
{
    private const string DaysSetting = "AuditRetention:Days";
    private const int DefaultDays = 365, MaximumDays = 36500, DeadlineSeconds = 60;
    private const string Invalid = "Invalid audit retention period.";
    private const string Failed = "Audit retention planning failed. Check read access and both migration histories.";

    /// <summary>Use the proposal only when the setting is absent. Reject signs, whitespace, zero and overflowing periods.</summary>
    internal static int ReadDays(IConfiguration configuration)
    {
        if (configuration[DaysSetting] is not { } raw)
        {
            return DefaultDays;
        }
        if (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var days) || days is < 1 or > MaximumDays)
        {
            throw new ArgumentException(Invalid);
        }
        return days;
    }

    /// <summary>Never invoke migration, provisioning, bootstrap or delivery. Suppress provider exceptions and all partial results.</summary>
    internal static async Task<int> PlanRetentionAsync(this IHost host)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(DeadlineSeconds));
        try
        {
            var days = ReadDays(host.Services.GetRequiredService<IConfiguration>());
            var report = await PlanAsync(host.Services, days, TimeProvider.System, deadline.Token);
            Console.WriteLine(JsonSerializer.Serialize(report, JsonSerializerOptions.Web));
            return 0;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Console.Error.WriteLine(Failed);
            return 1;
        }
    }

    /// <summary>Require exact migration histories and run with fresh contexts under the caller's single deadline.</summary>
    internal static async Task<RetentionReport> PlanAsync(IServiceProvider services,
        int days, TimeProvider clock, CancellationToken token)
    {
        await using var scope = services.CreateAsyncScope();
        var platform = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var sessions = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        await RequireReadyAsync<PlatformDbContext>(services, SchemaCatalog.Platform(platform.GetDatabaseProvider()), token);
        await RequireReadyAsync<AdminSessionDbContext>(services, SchemaCatalog.Sessions(sessions.GetDatabaseProvider()), token);
        var report = await RetentionReport.ReadAsync(platform, sessions, days, clock, token);
        token.ThrowIfCancellationRequested();
        return report;
    }

    /// <summary>Use the bounded history reader without creating a database or applying a migration.</summary>
    private static async Task RequireReadyAsync<T>(IServiceProvider services, IReadOnlyList<string> expected,
        CancellationToken token) where T : DbContext
    {
        var health = await new SchemaReadinessCheck<T>(services, expected).CheckHealthAsync(new HealthCheckContext(), token);
        token.ThrowIfCancellationRequested();
        if (health.Status != HealthStatus.Healthy)
        {
            throw new InvalidOperationException();
        }
    }
}
