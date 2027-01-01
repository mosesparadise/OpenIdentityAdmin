using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Advance only the real admission window on a single disposable issuer. Protocol time and request deadlines remain independent.</summary>
internal sealed class IssuerAdmissionClock : TimeProvider
{
    private const int Attempts = 600, Total = 1800;
    private long now;
    private IssuerAdmissionWindow? window;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <summary>Expose a fixed observation to concurrent Kestrel workers until the next test phase begins.</summary>
    public override long GetTimestamp() => Interlocked.Read(ref now);

    /// <summary>Install one real window before the host builds the account middleware.</summary>
    internal void Configure(IServiceCollection services)
    {
        Assert.Null(window);
        window = new IssuerAdmissionWindow(this);
        services.AddSingleton(window);
    }

    /// <summary>Start a fresh minute and occupy all but the requested number of uncredited attempts without generating network traffic.</summary>
    internal void LeaveAttempts(int available)
    {
        Assert.InRange(available, 0, Attempts);
        Advance();
        for (var index = available; index < Attempts; index++)
        {
            Reserve();
        }
    }

    /// <summary>Settle all but the last total permit synthetically. The final admission and subsequent denial use real HTTPS.</summary>
    internal void LeaveLastTotal()
    {
        Advance();
        for (var index = 1; index < Total; index++)
        {
            Reserve()();
        }
    }

    /// <summary>Move the test issuer to the exact next minute without advancing authentication or replay time.</summary>
    internal void Advance() => Interlocked.Add(ref now, TimeSpan.TicksPerMinute);

    /// <summary>Require each setup reservation to succeed on the same component used by the account middleware.</summary>
    private Action Reserve() => Assert.IsType<Action>(window!.TryReserve());
}
