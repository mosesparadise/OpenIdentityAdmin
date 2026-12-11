using Microsoft.EntityFrameworkCore;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Stores the issuer's one fixed admission budget, independent of browser, submitted name or instance.</summary>
internal sealed class OrdinarySignInWindow
{
    internal const int Singleton = 1;
    public int Id
    {
        get; set;
    }
    public long StartedAt
    {
        get; set;
    }
    public int Attempts
    {
        get; set;
    }

    /// <summary>Installs the fixed window in a migration so a runtime request never allocates throttle keys.</summary>
    internal static void Configure(ModelBuilder builder)
    {
        var window = builder.Entity<OrdinarySignInWindow>();
        window.Property(row => row.Id).ValueGeneratedNever();
        window.HasData(new OrdinarySignInWindow { Id = Singleton });
    }
}
