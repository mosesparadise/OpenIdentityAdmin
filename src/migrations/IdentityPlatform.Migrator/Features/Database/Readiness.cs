using IdentityPlatform.Infrastructure.Features.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace IdentityPlatform.Migrator.Features.Database;

/// <summary>Guard one-shot read-only operations against unknown, incomplete or unavailable stores.</summary>
internal static class Readiness
{
    /// <summary>Use the bounded history reader without creating a database or applying a migration.</summary>
    internal static async Task RequireReadyAsync<T>(IServiceProvider services, IReadOnlyList<string> expected,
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
