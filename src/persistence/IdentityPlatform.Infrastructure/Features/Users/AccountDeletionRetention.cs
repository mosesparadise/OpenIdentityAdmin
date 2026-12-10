using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Bounds operational status retention independently of permanent subject reservations and deployment-owned audit retention.</summary>
/// <example><code>var expired = new AccountDeletionRetention().Expired(completedAt, clock.GetUtcNow());</code></example>
public sealed class AccountDeletionRetention
{
    public const string Section = "AccountDeletion";
    private const int DefaultDays = 30, MaximumDays = 3650;
    public int StatusRetentionDays { get; set; } = DefaultDays;

    /// <summary>Rejects configuration outside the finite supported operational retention range.</summary>
    /// <example><code>if (!options.IsValid()) { throw new InvalidOperationException(); }</code></example>
    public bool IsValid() => StatusRetentionDays is >= 1 and <= MaximumDays;

    /// <summary>Uses the same inclusive UTC cutoff for status visibility and bounded physical pruning.</summary>
    /// <example><code>if (options.Expired(job.UpdatedAt, clock.GetUtcNow())) { return Results.NotFound(); }</code></example>
    public bool Expired(long updatedAt, DateTimeOffset now) => updatedAt <= Cutoff(now);

    /// <summary>Computes the cutoff only from validated operator configuration.</summary>
    internal long Cutoff(DateTimeOffset now) => IsValid() ? now.AddDays(-StatusRetentionDays).ToUnixTimeSeconds() : throw new InvalidOperationException();
}

/// <summary>Shares one validated status-retention contract between API reads and the cleanup worker.</summary>
/// <example><code>builder.Services.AddAccountDeletionRetention();</code></example>
public static class AccountDeletionRegistration
{
    private const string InvalidRetention = "Account deletion status retention must be between 1 and 3650 days.";
    /// <summary>Binds only the dedicated operational retention section and fails startup on invalid settings.</summary>
    /// <example><code>builder.Services.AddAccountDeletionRetention();</code></example>
    public static IServiceCollection AddAccountDeletionRetention(this IServiceCollection services)
    {
        services.AddOptions<AccountDeletionRetention>().BindConfiguration(AccountDeletionRetention.Section)
            .Validate(options => options.IsValid(), InvalidRetention).ValidateOnStart();
        return services;
    }
}
