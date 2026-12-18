using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.AuditDelivery;
using IdentityPlatform.Infrastructure.Features.QueueDiagnostics;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Persistence.Tests.Features.ProviderCompatibility;

/// <summary>Exercise all queue reads on real stores without processing or pruning the witnesses.</summary>
public sealed class OperationalDiagnosticsTests
{
    private const int FirstQueuedSequence = 2, TerminalSequence = Limit + 2, TicketRows = 2;
    private const int Limit = 64, Oldest = 300, Recent = 60, Hour = 3600;
    private const long Now = 1800000000;
    private const string Private = "private-canary", Completed = "completed";

    /// <summary>Keep both runnable states, isolate the BFF partitions and preserve history while sampling.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_MixedQueues_When_Sampling_Then_OnlyBoundedOutstandingWorkIsReported(string provider)
    {
        await using var fixture = await ManagedSchemaFixture.CreateAsync(provider);
        await using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = fixture.Token;
        await SeedJobsAsync(db, token);
        using var metrics = new QueueMetrics(QueueMetrics.Worker, new Clock(), WorkQueue.ApplicationGrants,
            WorkQueue.SubjectGrants, WorkQueue.AccountDeletion, WorkQueue.CatalogueDeletion, WorkQueue.Platform);
        using var sampler = new QueueSampler<PlatformDbContext>(fixture.Services.GetRequiredService<IServiceScopeFactory>(),
            metrics, new Clock(), NullLogger<QueueSampler<PlatformDbContext>>.Instance);
        await sampler.SampleAsync(token);
        Assert.All(metrics.Queues, state => Assert.True(state.Healthy));
        var samples = metrics.Queues.ToDictionary(state => state.Queue, state => state.Last);
        Assert.Equal(new QueueSample(1, false, Recent, Now), samples[WorkQueue.ApplicationGrants]);
        Assert.Equal(new QueueSample(Limit, false, Oldest, Now), samples[WorkQueue.SubjectGrants]);
        Assert.Equal(new QueueSample(1, false, 0, Now), samples[WorkQueue.AccountDeletion]);
        Assert.Equal(new QueueSample(1, false, Recent, Now), samples[WorkQueue.CatalogueDeletion]);
        Assert.Equal(new QueueSample(0, false, 0, Now), samples[WorkQueue.Platform]);
        db.Add(Subject(Limit + 1, GrantJobState.Queued, Recent));
        await db.SaveChangesAsync(token);
        await sampler.SampleAsync(token);
        Assert.Equal(new QueueSample(Limit, true, Oldest, Now), metrics.Queues.Single(state => state.Queue == WorkQueue.SubjectGrants).Last);
        Assert.Equal(2, await db.Set<AccountDeletionJob>().CountAsync(token));
        Assert.Equal(Limit + 2, await db.Set<SubjectGrantJob>().CountAsync(token));
        await RequireSessionsAsync(scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>(), token);
    }

    /// <summary>Combine queued and processing rows at the exact cap with an older terminal witness.</summary>
    private static async Task SeedJobsAsync(PlatformDbContext db, CancellationToken token)
    {
        var job = GrantSchemaRows.Add(db).Job;
        job.State = GrantJobState.Processing;
        job.ObservedAt = Now - Recent;
        CatalogueSchemaRows.Add(db).ObservedAt = Now - Recent;
        db.Add(Subject(1, GrantJobState.Processing, Oldest));
        for (var index = FirstQueuedSequence; index <= Limit; index++)
        {
            db.Add(Subject(index, GrantJobState.Queued, Recent));
        }
        db.Add(Subject(TerminalSequence, GrantJobState.Succeeded, Hour));
        db.AddRange(new ClosedAccountSubject { SubjectId = Private }, new ClosedAccountSubject { SubjectId = Completed });
        db.Add(new AccountDeletionJob { SubjectId = Private, Id = Guid.NewGuid(), UpdatedAt = Now + 1, State = AccountDeletionState.Pending });
        db.Add(new AccountDeletionJob { SubjectId = Completed, Id = Guid.NewGuid(), State = AccountDeletionState.Completed });
        await db.SaveChangesAsync(token);
    }

    /// <summary>Generate independent subject decisions with unique sequence numbers.</summary>
    private static SubjectGrantJob Subject(int sequence, GrantJobState state, long age) => new()
    {
        Subject = Private,
        Sequence = sequence,
        Snapshot = Private,
        Actor = Private,
        Approval = Guid.NewGuid(),
        State = state,
        ObservedAt = Now - age,
        Total = 1,
        Processed = state == GrantJobState.Succeeded ? 1 : 0
    };

    /// <summary>Distinguish future probes, overdue retries and delivered records in the independent BFF ledger.</summary>
    private static async Task RequireSessionsAsync(AdminSessionDbContext sessions, CancellationToken token)
    {
        await sessions.Database.MigrateAsync(token);
        sessions.AddRange(Dispatch(AuditJournal.Browser, Now + Hour), Dispatch(AuditJournal.Ticket, Now - Oldest),
            Dispatch(AuditJournal.Browser, null), Dispatch(AuditJournal.Ticket, Now));
        await sessions.SaveChangesAsync(token);
        Assert.Equal(new QueueSample(1, false, 0, Now), await QueueSample.ReadAsync(sessions, WorkQueue.Browser, Now, token));
        Assert.Equal(new QueueSample(TicketRows, false, Oldest, Now), await QueueSample.ReadAsync(sessions, WorkQueue.Ticket, Now, token));
    }

    /// <summary>Create pending or completed synthetic receipts without files or credentials.</summary>
    private static AuditDispatch Dispatch(AuditJournal journal, long? due) => new()
    {
        EventId = Guid.NewGuid(),
        Revision = Guid.NewGuid(),
        Journal = journal,
        DueAt = due,
        DeliveredAt = due is null ? Now : null,
        Attempts = 1
    };

    private sealed class Clock : TimeProvider
    {
        /// <summary>Hold both stores to one reference second.</summary>
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(Now);
    }
}
