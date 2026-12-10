using IdentityPlatform.Infrastructure.Features.Users;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Checks the shared operator configuration and exact expiry used by status reads and physical pruning.</summary>
public sealed class AccountDeletionRetentionTests
{
    private const string Setting = "AccountDeletion:StatusRetentionDays";
    private const int DefaultDays = 30;
    private const long CompletedAt = 1796904000;

    /// <summary>Rejects disabled or unbounded retention through the real options binder rather than silently accepting defaults.</summary>
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("3651")]
    public void Given_InvalidRetention_When_OptionsAreResolved_Then_ConfigurationFails(string value)
    {
        using var services = Services(value);
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<AccountDeletionRetention>>().Value);
    }

    /// <summary>Distinguishes one second before expiry from the exact inclusive deadline for default and configured retention.</summary>
    [Theory]
    [InlineData(null, DefaultDays)]
    [InlineData("1", 1)]
    [InlineData("3650", 3650)]
    public void Given_BoundedRetention_When_DeadlineIsReached_Then_StatusExpiresExactly(string? value, int days)
    {
        using var services = Services(value);
        var options = services.GetRequiredService<IOptions<AccountDeletionRetention>>().Value;
        Assert.Equal(days, options.StatusRetentionDays);
        var completed = DateTimeOffset.FromUnixTimeSeconds(CompletedAt);
        Assert.False(options.Expired(completed.ToUnixTimeSeconds(), completed.AddDays(days).AddSeconds(-1)));
        Assert.True(options.Expired(completed.ToUnixTimeSeconds(), completed.AddDays(days)));
    }

    /// <summary>Uses the same configuration section and validation registration as both production hosts.</summary>
    private static ServiceProvider Services(string? value)
    {
        var settings = new Dictionary<string, string?>();
        if (value is not null)
        {
            settings.Add(Setting, value);
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddAccountDeletionRetention();
        return services.BuildServiceProvider();
    }
}
