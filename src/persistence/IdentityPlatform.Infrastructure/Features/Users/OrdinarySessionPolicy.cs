using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Infrastructure.Features.Users;

/// <summary>Bounds issuer-only password admission, session duration and ended-session storage.</summary>
/// <example><code>services.AddOrdinarySessionPolicy();</code></example>
public sealed class OrdinarySessionPolicy
{
    public const string Section = "OrdinarySession", Prefix = "o1.";
    internal const int LifetimeSeconds = 900, HandleBytes = 30, HandleLength = 43, WindowSeconds = 60;
    private const int DefaultAttempts = 120, MaximumAttempts = 600, DefaultDays = 30, MaximumDays = 3650;
    public int AttemptsPerMinute { get; set; } = DefaultAttempts;
    public int RetentionDays { get; set; } = DefaultDays;

    /// <summary>Rejects unbounded or unusable admission and retention settings.</summary>
    /// <example><code>if (!policy.IsValid()) throw new InvalidOperationException();</code></example>
    public bool IsValid() => AttemptsPerMinute is >= 1 and <= MaximumAttempts && RetentionDays is >= 1 and <= MaximumDays;

    /// <summary>Accepts only the ordinary scheme's complete fixed-length base64url handle.</summary>
    /// <example><code>if (!OrdinarySessionPolicy.IsHandle(handle)) return Results.Unauthorized();</code></example>
    public static bool IsHandle(string? handle) => handle is { Length: HandleLength } && handle.StartsWith(Prefix, StringComparison.Ordinal)
        && handle.AsSpan(Prefix.Length).IndexOfAnyExcept(HandleCharacters) < 0;

    private static readonly System.Buffers.SearchValues<char> HandleCharacters =
        System.Buffers.SearchValues.Create("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-_");
}

/// <summary>Registers the shared issuer and retention-worker settings.</summary>
/// <example><code>services.AddOrdinarySessionPolicy();</code></example>
public static class OrdinarySessionRegistration
{
    private const string Invalid = "Ordinary account session policy is invalid.";

    /// <summary>Validates the shared operational limits before the process begins serving requests.</summary>
    /// <example><code>services.AddOrdinarySessionPolicy();</code></example>
    public static IServiceCollection AddOrdinarySessionPolicy(this IServiceCollection services)
    {
        services.AddOptions<OrdinarySessionPolicy>().BindConfiguration(OrdinarySessionPolicy.Section)
            .Validate(policy => policy.IsValid(), Invalid).ValidateOnStart();
        return services;
    }
}
