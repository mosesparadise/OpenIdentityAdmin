namespace IdentityPlatform.Infrastructure.Features.Identity.Factors;

/// <summary>Carries native state and the original issuer time inside a purpose-bound protected envelope.</summary>
internal sealed record PasskeyTicket(string State, long Issued)
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>Rejects a future or expired challenge at every operation boundary.</summary>
    internal bool Current(TimeProvider clock)
    {
        var now = clock.GetUtcNow().UtcTicks;
        return Issued > 0 && now >= Issued && now - Issued < Lifetime.Ticks && !string.IsNullOrEmpty(State);
    }
}
