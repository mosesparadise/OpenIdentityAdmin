using System.Globalization;
using System.Text.Json;
using IdentityPlatform.Database;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Features.Health;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Migrator.Features.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Migrator.Features.ConfigurationHealth;

/// <summary>Freeze the page before building the host and emit only a completed report from the selected Platform schema.</summary>
internal static class Setup
{
    private const string Section = "ConfigurationHealth", Page = "Page";
    private const string Invalid = "Invalid configuration health options.";
    private const string Failed = "Configuration health check failed. Check Platform read access, migration history and registration data.";
    private const int DeadlineSeconds = 60;

    /// <summary>Reject orphan options, unknown fields and noncanonical page indices. Never fall through to an implicit upgrade.</summary>
    internal static void BindHealthPage(this HostApplicationBuilder builder, bool selected)
    {
        var section = builder.Configuration.GetSection(Section);
        if (!selected && section.Exists() || section.Value is not null || section.GetChildren().Any(child =>
            !string.Equals(child.Key, Page, StringComparison.OrdinalIgnoreCase) || child.GetChildren().Any()))
        {
            throw new ArgumentException(Invalid);
        }
        if (!selected)
        {
            return;
        }
        var raw = section[Page];
        var page = 0;
        if (raw is not null && (!int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out page) ||
            page > ConfigurationReport.MaximumPage || raw != page.ToString(CultureInfo.InvariantCulture)))
        {
            throw new ArgumentException(Invalid);
        }
        builder.Services.AddSingleton(new HealthPage(page));
    }

    /// <summary>A successful scan may have findings. Storage errors and deadlines produce only a fixed diagnostic.</summary>
    internal static async Task<int> CheckConfigurationAsync(this IHost host)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(DeadlineSeconds));
        try
        {
            var page = host.Services.GetRequiredService<HealthPage>();
            var report = await CheckAsync(host.Services, page.Index, TimeProvider.System, deadline.Token);
            var json = JsonSerializer.Serialize(report, JsonSerializerOptions.Web);
            deadline.Token.ThrowIfCancellationRequested();
            Console.WriteLine(json);
            return 0;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            Console.Error.WriteLine(Failed);
            return 1;
        }
    }

    /// <summary>Verify readiness without migrating the Platform database or opening a session store.</summary>
    internal static async Task<ConfigurationReport> CheckAsync(IServiceProvider services, int page, TimeProvider clock, CancellationToken token)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await Readiness.RequireReadyAsync<PlatformDbContext>(services, SchemaCatalog.Platform(db.GetDatabaseProvider()), token);
        return await ConfigurationReport.ReadAsync(db, page, clock, token);
    }

    internal sealed record HealthPage(int Index);
}
