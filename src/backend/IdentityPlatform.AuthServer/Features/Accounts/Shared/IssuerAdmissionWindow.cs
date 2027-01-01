namespace IdentityPlatform.AuthServer.Features.Accounts.Shared;

/// <summary>Bounds all protected traffic per issuer and keeps the smaller attempt budget until a verified machine response is published.</summary>
internal sealed class IssuerAdmissionWindow
{
    internal const int TotalPerMinute = 1800;
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(1);
    private readonly Lock gate = new();
    private readonly TimeProvider clock;
    private long opened;
    private long latest;
    private int charged;
    private int total;

    /// <summary>Start the first fixed minute from a single reading of the issuer's monotonic clock.</summary>
    internal IssuerAdmissionWindow(TimeProvider clock)
    {
        this.clock = clock;
        opened = latest = clock.GetTimestamp();
    }

    /// <summary>Reject immediately at either ceiling. An admitted request owns a one-use credit for successful machine publication only.</summary>
    internal Action? TryReserve()
    {
        lock (gate)
        {
            if (!TryObserve(out var now))
            {
                return null;
            }
            if (clock.GetElapsedTime(opened, now) >= Duration)
            {
                opened = now;
                total = 0;
                charged = 0;
            }
            if (charged >= AccountPolicy.RequestsPerMinute || total >= TotalPerMinute)
            {
                return null;
            }
            total++;
            charged++;
            return CreditFor(opened);
        }
    }

    /// <summary>Return this attempt once within its original minute. The total charge is permanent even on success.</summary>
    private Action CreditFor(long window)
    {
        var used = false;
        return () =>
        {
            lock (gate)
            {
                if (used || window != opened)
                {
                    return;
                }
                used = true;
                if (TryObserve(out var now) && clock.GetElapsedTime(window, now) < Duration)
                {
                    charged--;
                }
            }
        };
    }

    /// <summary>While holding the gate, retain the time floor even if an expired credit cannot be returned.</summary>
    private bool TryObserve(out long now)
    {
        now = clock.GetTimestamp();
        if (now < latest)
        {
            return false;
        }
        latest = now;
        return true;
    }
}
