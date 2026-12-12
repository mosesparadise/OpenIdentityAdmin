using System.Runtime.ExceptionServices;
using IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Identity;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises actual production worker composition against both providers without manufacturing actor authorization.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountDeletionWorkerTests(BootstrapFixture fixture)
{
    private const int Contenders = 2, Backlog = 129, RetainedDays = 31, RemainingReceipts = 3, PermanentReservations = 4;
    private const string PendingSuffix = "-pending", PausedSuffix = "-paused", RecentSuffix = "-recent";
    private const string Subject = "worker-deletion-subject", Name = "worker-deletion-name", Payload = "synthetic-private-data";
    private const string SessionSubject = "worker-session-owner", OrdinarySession = "o1.aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", LegacySession = "legacy-worker-session";
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(45), ObservationInterval = TimeSpan.FromMilliseconds(25);

    /// <summary>Both real workers contend before restartable batches remove the profile and commit exactly one completion audit.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_QueuedAccountDeletion_When_TwoHostedWorkersContend_Then_OneCompletionAndScrubbedHistoryRemain(string provider)
    {
        await using var test = await ApplicationMutationFixture.CreateAsync(fixture, provider);
        var id = await SeedAsync(test);
        await RequireAdmissionAsync(test, id);
        var lease = test.Scenario.Account.Journey.Lease;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(test.Token);
        deadline.CancelAfter(Deadline);
        await using var first = GrantWorkerTests.CreateHost(provider, lease.RuntimeConnection, test.Clock);
        await using var second = GrantWorkerTests.CreateHost(provider, lease.RuntimeConnection, test.Clock);
        await using var held = await GovernanceLock.AcquireAsync(lease);
        ExceptionDispatchInfo? failure = null;
        try
        {
            await first.StartAsync(deadline.Token);
            await second.StartAsync(deadline.Token);
            await held.ObserveOwnedAsync(lease, Contenders, deadline.Token);
        }
        catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
        finally { await held.DisposeAsync(); }
        if (failure is null)
        {
            await ObserveAsync(test, id, deadline.Token);
        }
        await first.StopAsync(deadline.Token);
        await second.StopAsync(deadline.Token);
        failure?.Throw();
        await RequireCompletedAsync(test, id);
    }

    /// <summary>Prunes only expired completed metadata while preserving pending work, paused work, current status, audit and permanent reservations.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ExpiredCompletedStatus_When_QueuePrunes_Then_OnlyCompletedReceiptIsRemoved(string provider)
    {
        await using var test = await ApplicationMutationFixture.CreateAsync(fixture, provider);
        var id = await SeedAsync(test);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var job = await db.Set<AccountDeletionJob>().SingleAsync(row => row.Id == id, test.Token);
        job.State = AccountDeletionState.Completed;
        job.UpdatedAt = test.Clock.GetUtcNow().AddDays(-RetainedDays).ToUnixTimeSeconds();
        job.AcceptedAt = job.UpdatedAt;
        var pending = Job(test, Subject + PendingSuffix, AccountDeletionState.Pending, job.UpdatedAt);
        var paused = Job(test, Subject + PausedSuffix, AccountDeletionState.InterventionRequired, job.UpdatedAt);
        var recent = Job(test, Subject + RecentSuffix, AccountDeletionState.Completed, test.Clock.GetUtcNow().ToUnixTimeSeconds());
        foreach (var row in new[] { pending, paused, recent })
        {
            db.Add(new ClosedAccountSubject { SubjectId = row.SubjectId });
            db.Add(row);
        }
        await db.SaveChangesAsync(test.Token);
        var auditCount = await db.Set<SecurityAuditIntent>().CountAsync(test.Token);
        await using var worker = GrantWorkerTests.CreateHost(provider, test.Scenario.Account.Journey.Lease.RuntimeConnection, test.Clock);
        var queue = await AccountDeletionQueue.ReadAsync(worker.Services.GetRequiredService<IServiceScopeFactory>(), test.Clock, null, test.Token);
        Assert.Contains(pending.Id, queue);
        Assert.False(await db.Set<AccountDeletionJob>().AsNoTracking().AnyAsync(row => row.Id == id, test.Token));
        Assert.Equal(RemainingReceipts, await db.Set<AccountDeletionJob>().CountAsync(test.Token));
        Assert.Equal(PermanentReservations, await db.Set<ClosedAccountSubject>().CountAsync(test.Token));
        Assert.Equal(auditCount, await db.Set<SecurityAuditIntent>().CountAsync(test.Token));
    }

    /// <summary>Seeds an admitted-job component fixture; the actor is an actual enrolled administrator from the native journey.</summary>
    private static async Task<Guid> SeedAsync(ApplicationMutationFixture test)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Add(new PlatformUser { Id = Subject, UserName = Name, NormalizedUserName = Name.ToUpperInvariant(), IsEnabled = false });
        db.Add(new ClosedAccountSubject { SubjectId = Subject });
        var expired = test.Clock.GetUtcNow().AddDays(-RetainedDays).ToUnixTimeSeconds();
        db.Add(new ResetCooldown { Subject = Subject, Recipient = Subject, ExpiresAt = expired });
        db.Add(new ResetCooldown { Subject = Name, Recipient = Name, ExpiresAt = long.MaxValue });
        db.Add(new RegistrationRequest { Id = Guid.NewGuid(), Recipient = Subject, Envelope = [1], ExpiresAt = expired });
        db.Add(new RegistrationRequest { Id = Guid.NewGuid(), Recipient = Name, Envelope = [1], ExpiresAt = long.MaxValue });
        db.AddRange(new LocalIdentitySession { Id = OrdinarySession, UserId = SessionSubject, SecurityStamp = Name, ExpiresAt = expired },
            new LocalIdentitySession { Id = LegacySession, UserId = SessionSubject, SecurityStamp = Name, ExpiresAt = expired });
        var job = Job(test, Subject, AccountDeletionState.Pending, test.Clock.GetUtcNow().ToUnixTimeSeconds());
        db.Add(job);
        for (var index = 0; index < Backlog; index++)
        {
            db.Add(new IdentityUserClaim<string> { UserId = Subject, ClaimType = Name, ClaimValue = Payload });
            db.Add(new OpenIddictEntityFrameworkCoreToken
            {
                Id = Guid.NewGuid().ToString(),
                Subject = Subject,
                Status = Statuses.Valid,
                Type = TokenTypeIdentifiers.RefreshToken,
                Payload = Payload
            });
        }
        await IdentityChangeAudit.SaveAsync(db, job.OriginalActorId, Subject, AccountDeletionJob.TargetType, AccountDeletionJob.Accepted, job.Id, job.AcceptedAt, test.Token);
        return job.Id;
    }

    /// <summary>Proves an otherwise runnable durable row cannot authorize cleanup without its matching original acceptance audit.</summary>
    private static async Task RequireAdmissionAsync(ApplicationMutationFixture test, Guid id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var audit = await db.Set<SecurityAuditIntent>().SingleAsync(row => row.CorrelationId == id && row.Event == AccountDeletionJob.Accepted, test.Token);
        db.Remove(audit);
        await db.SaveChangesAsync(test.Token);
        await Assert.ThrowsAsync<InvalidOperationException>(() => AccountDeletionProcessor.ExecuteAsync(test.Api.GetRequiredService<IServiceScopeFactory>(), id, test.Clock, test.Token));
        Assert.Equal(Backlog, await db.Set<OpenIddictEntityFrameworkCoreToken>().CountAsync(row => row.Subject == Subject && row.Status == Statuses.Valid, test.Token));
        Assert.Equal(AccountDeletionState.Pending, (await db.Set<AccountDeletionJob>().AsNoTracking().SingleAsync(row => row.Id == id, test.Token)).State);
        db.Add(audit);
        await db.SaveChangesAsync(test.Token);
    }

    /// <summary>Creates finite safe queued metadata without storing identifying account fields.</summary>
    private static AccountDeletionJob Job(ApplicationMutationFixture test, string subject, AccountDeletionState state, long now) => new()
    {
        Id = Guid.NewGuid(),
        SubjectId = subject,
        ActorId = test.Scenario.Account.ActorId,
        OriginalActorId = test.Scenario.Account.ActorId,
        AcceptedVersion = UserProfileVersion.Create(subject, Payload),
        AcceptedAt = now,
        UpdatedAt = now,
        Revision = 1,
        State = state
    };

    /// <summary>Observes persisted work under a single deadline rather than retrying a mutation or invoking the processor directly.</summary>
    private static async Task ObserveAsync(ApplicationMutationFixture test, Guid id, CancellationToken token)
    {
        while (true)
        {
            await using var scope = test.Scope();
            var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var row = await database.Set<AccountDeletionJob>().AsNoTracking()
                .SingleAsync(job => job.Id == id, token);
            Assert.NotEqual(AccountDeletionState.InterventionRequired, row.State);
            if (row.State == AccountDeletionState.Completed && !await database.Set<LocalIdentitySession>().AnyAsync(session => session.Id == OrdinarySession, token))
            {
                Assert.Equal(Name, await database.Set<ResetCooldown>().Select(row => row.Subject).SingleAsync(token));
                Assert.Equal(Name, await database.Set<RegistrationRequest>().Select(request => request.Recipient).SingleAsync(token));
                Assert.True(await database.Set<LocalIdentitySession>().AnyAsync(session => session.Id == LegacySession, token));
                return;
            }
            await Task.Delay(ObservationInterval, token);
        }
    }

    /// <summary>Checks original native rows and the actual profile independently of the worker's status projection.</summary>
    private static async Task RequireCompletedAsync(ApplicationMutationFixture test, Guid id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Users.AnyAsync(row => row.Id == Subject, test.Token));
        Assert.True(await db.Set<ClosedAccountSubject>().AnyAsync(row => row.SubjectId == Subject, test.Token));
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == AccountDeletionJob.Completed && row.CorrelationId == id, test.Token));
        var tokens = await db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Subject == Subject).ToArrayAsync(test.Token);
        Assert.Equal(Backlog, tokens.Length);
        Assert.All(tokens, row => { Assert.Equal(Statuses.Revoked, row.Status); Assert.Null(row.Payload); Assert.Null(row.Properties); Assert.Null(row.ReferenceId); });
    }
}
