using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Observes the durable mail consumer through its real hosted lifecycle and native queue.</summary>
internal static class RecoveryDispatchEvidence
{
    private const int DeadlineSeconds = 30;

    /// <summary>Waits for the worker to finish draining available work or handling a relay failure before observing its committed state.</summary>
    internal static async Task DrainAsync(ApplicationHttpFixture test, RecoveryMail relay, TimeProvider source, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        var clock = new PollClock(source);
        using var worker = new RecoveryMailWorker(test.Environment.IssuerServices.GetRequiredService<IServiceScopeFactory>(), relay,
            clock, NullLogger<RecoveryMailWorker>.Instance);
        await worker.StartAsync(deadline.Token);
        try
        {
            await clock.Polling.Task.WaitAsync(deadline.Token);
        }
        finally { await worker.StopAsync(deadline.Token); }
    }

    /// <summary>Pending requests are consumed without sending after a profile change, delivery key rotation or promotion into a reserved role.</summary>
    internal static async Task RequireSuppressedAsync(ApplicationHttpFixture test, RecoveryMail relay, string id, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        var request = await db.Set<RecoveryRequest>().SingleAsync(row => row.UserId == id, token);
        var binding = RecoveryRequest.Bind(user, confirmAddress: false)!;
        var now = test.Now.ToUnixTimeSeconds();
        request.Begin(binding, confirmAddress: false, now);
        user.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(token);
        await RequireConsumedAsync(test, db, relay, request, token);

        binding = RecoveryRequest.Bind(user, confirmAddress: false)!;
        request.Begin(binding, confirmAddress: false, now);
        request.Verifier = new string('0', RecoveryRequest.BindingLength);
        await db.SaveChangesAsync(token);
        await RequireConsumedAsync(test, db, relay, request, token);

        await RequireIneligibleQueueAsync(test, db, relay, request, binding, now, token);
        const string DisplayAddress = "Owner <holder@example.test>";
        var originalAddress = user.Email;
        user.Email = DisplayAddress;
        request.Begin(RecoveryRequest.Bind(user, confirmAddress: false)!, confirmAddress: false, now);
        await db.SaveChangesAsync(token);
        await RequireConsumedAsync(test, db, relay, request, token);
        user.Email = originalAddress;

        request.Begin(binding, confirmAddress: false, now);
        await db.SaveChangesAsync(token);
        await AccountEditorEvidence.AddReservedRoleAsync(test, id);
        await RequireConsumedAsync(test, db, relay, request, token);
    }

    /// <summary>Exhausted, expired and leased requests stay untouched even while the consumer is running.</summary>
    private static async Task RequireIneligibleQueueAsync(ApplicationHttpFixture test, PlatformDbContext db, RecoveryMail relay, RecoveryRequest request,
        string binding, long now, CancellationToken token)
    {
        using var worker = new RecoveryMailWorker(test.Environment.IssuerServices.GetRequiredService<IServiceScopeFactory>(), relay,
            TimeProvider.System, NullLogger<RecoveryMailWorker>.Instance);
        request.Begin(binding, confirmAddress: false, now);
        request.Attempts = RecoveryRequest.MaximumDeliveries;
        await db.SaveChangesAsync(token);
        Assert.False(await worker.DispatchAsync(token));
        request.Attempts = 0;
        request.ExpiresAt = now;
        await db.SaveChangesAsync(token);
        Assert.False(await worker.DispatchAsync(token));
        request.Begin(binding, confirmAddress: false, now);
        request.NextAttemptAt = request.ExpiresAt;
        await db.SaveChangesAsync(token);
        Assert.False(await worker.DispatchAsync(token));
        await db.Entry(request).ReloadAsync(token);
        Assert.Equal(0, request.Attempts);
        Assert.Null(request.Verifier);
    }

    /// <summary>A fresh database read distinguishes cancellation of an ineligible request from transport failure or acknowledgement.</summary>
    private static async Task RequireConsumedAsync(ApplicationHttpFixture test, PlatformDbContext db, RecoveryMail relay, RecoveryRequest request, CancellationToken token)
    {
        using var worker = new RecoveryMailWorker(test.Environment.IssuerServices.GetRequiredService<IServiceScopeFactory>(), relay,
            TimeProvider.System, NullLogger<RecoveryMailWorker>.Instance);
        Assert.True(await worker.DispatchAsync(token));
        await db.Entry(request).ReloadAsync(token);
        Assert.True(request.Consumed);
        Assert.False(request.Delivered);
        Assert.Null(request.Verifier);
        Assert.Equal(1, request.Attempts);
        Assert.False(await worker.DispatchAsync(token));
    }

    /// <summary>Signals the actual idle or backoff timer while retaining the requested reference time and real cancellation behavior.</summary>
    private sealed class PollClock(TimeProvider source) : TimeProvider
    {
        internal TaskCompletionSource Polling { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Reads the chosen provider time for queue eligibility and delivery leases.</summary>
        public override DateTimeOffset GetUtcNow() => source.GetUtcNow();

        /// <summary>Signals that the worker reached the poll delay after finishing its database and SMTP operations.</summary>
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = source.CreateTimer(callback, state, dueTime, period);
            Polling.TrySetResult();
            return timer;
        }
    }
}
