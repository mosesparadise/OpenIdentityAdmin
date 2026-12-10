using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises the production credential decision while real account transactions own its native governance boundary.</summary>
[Collection("administrator-bootstrap")]
public sealed class OrdinarySessionAdmissionTests(BootstrapFixture fixture)
{
    private const string Reset = "reset", Disable = "disable", Delete = "delete", Update = "UPDATE";
    private const string WriterGate = "PilotProtocolGate", Waiting = "%UPDATE%AdministratorGovernance%";
    private const string Recovery = "/recovery-requests", DisableRoute = "/disable";
    private const string Confirm = """{"confirmed":true}""", DisableReason = """{"reason":"security","confirmed":true}""";
    private const string Started = "OrdinarySessionStarted", NextPassword = "Synthetic-new-owner-passphrase-02!";
    internal const string Password = "Synthetic-ordinary-admission-passphrase-01!";
    private const string NamePrefix = "ordinary-race-", UsernameField = "Username", PasswordField = "Password", SetCookie = "Set-Cookie";
    private const string UnexpectedSession = "The pre-change password received an ordinary session.";
    private const string CookieAssignment = "=", SignedOut = "You’re signed out";
    private const int Competitor = 1, MaximumBatches = 8;
    private static readonly TimeSpan Delivery = TimeSpan.FromSeconds(20);

    /// <summary>Pauses each authentic writer after a positive native lock update; proves that a waiting old-password admission sees the committed change.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_CompetingAccountChanges_When_OrdinaryAdmissionWaits_Then_ResetDisableAndDeletionWinUnderTheNativeLock(string provider)
    {
        var gate = new DatabaseCommandGate();
        // Observe the same native lock through the real issuer and management service roots.
        void Configure(IServiceCollection services) => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(gate));
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System),
            configureApi: Configure, configureIssuer: Configure);
        foreach (var change in new[] { Reset, Disable, Delete })
        {
            var name = NamePrefix + change;
            var id = await OrdinarySessionCandidates.SeedAsync(test.Environment, name);
            await using var scope = test.Environment.IssuerServices.CreateAsyncScope();
            var session = scope.ServiceProvider.GetRequiredService<OrdinarySessionService>();
            var token = TestContext.Current.CancellationToken;
            var original = await session.SignInAsync(name, Password, null, token);
            Assert.True(original is not null && await session.GetUsernameAsync(original, token) == name);
            var commit = await PrepareAsync(test, id, name, change, token);
            await RequireWaitAsync(test, gate, commit, () => session.SignInAsync(name, Password, null, token));
            Assert.True(await session.GetUsernameAsync(original, token) is null);
            await OrdinarySessionCandidates.RequireCountsAsync(test.Environment, id, 1, 1);
            if (change == Reset)
            {
                Assert.True(await session.SignInAsync(name, NextPassword, null, token) is not null);
            }
            if (change == Delete)
            {
                await RequireReusedNameAsync(test, session, id, name, original!, token);
            }
        }
    }

    /// <summary>Runs native cleanup through completion and proves that the released name and a fresh credential belong to a different subject.</summary>
    private static async Task RequireReusedNameAsync(ApplicationHttpFixture test, OrdinarySessionService sessions, string id, string name, string original, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var jobs = db.Set<AccountDeletionJob>().AsNoTracking().Where(row => row.SubjectId == id);
        var job = await jobs.SingleAsync(token);
        Assert.Equal(AccountDeletionState.Pending, job.State);
        var factory = test.Environment.Api!.Services.GetRequiredService<IServiceScopeFactory>();
        for (var batch = 0; batch < MaximumBatches && await jobs.AnyAsync(row => row.State == AccountDeletionState.Pending, token); batch++)
        {
            Assert.True(await AccountDeletionProcessor.ExecuteAsync(factory, job.Id, test.Environment.Issuer.Account.Journey.Clock, token));
        }
        Assert.Equal(AccountDeletionState.Completed, await jobs.Select(row => row.State).SingleAsync(token));
        using var created = await AccountEditorWire.SendAsync(test, HttpMethod.Post, direct: true, name: name);
        var (replacement, _) = await AccountEditorWire.ProfileAsync(test, created, HttpStatusCode.Created, name, null);
        Assert.NotEqual(id, replacement);
        await DeletionStorage.AddPasswordAsync(test, replacement, NextPassword);
        var fresh = await sessions.SignInAsync(name, NextPassword, null, token);
        Assert.True(fresh is not null && await sessions.GetUsernameAsync(fresh, token) == name);
        Assert.True(await sessions.GetUsernameAsync(original, token) is null);
    }

    /// <summary>A native wait-graph observation, owned positive control and separate post-commit verification distinguish serialization from an incidental denial.</summary>
    private static async Task RequireWaitAsync(ApplicationHttpFixture test, DatabaseCommandGate gate, Func<Task> commit, Func<Task<string?>> admit)
    {
        var token = TestContext.Current.CancellationToken;
        gate.Arm(WriterGate, Update);
        var writer = commit();
        Task<string?>? reader = null;
        Task? observation = null;
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            var blocker = await gate.WaitAsync(writer, token);
            reader = admit();
            observation = DatabaseWaiters.ObserveOwnedAsync(test.Environment.Issuer.Account.Journey.Lease, blocker, Waiting, Competitor, lifetime.Token);
            Assert.True(ReferenceEquals(observation, await Task.WhenAny(observation, writer, reader)));
            await observation;
            gate.Release();
            await writer;
            Assert.True(await reader is null, UnexpectedSession);
        }
        finally
        {
            gate.Release();
            await lifetime.CancelAsync();
            await WitnessEvidence.DrainAsync(writer, reader, observation);
        }
    }

    /// <summary>Gets real protected management review versions or a real mailed reset credential before the race begins.</summary>
    private static async Task<Func<Task>> PrepareAsync(ApplicationHttpFixture test, string id, string name, string change, CancellationToken token)
    {
        var path = DeletionWire.Path(id);
        if (change == Delete)
        {
            var tag = await DeletionWire.ReviewAsync(test, id, name, enabled: true);
            return async () =>
            {
                using var response = await DeletionWire.DeleteAsync(test, id, tag);
                await DeletionWire.ReceiptAsync(test, response, id);
            };
        }
        path += change == Disable ? DisableRoute : Recovery;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        var version = review.Headers.ETag?.ToString();
        Assert.False(string.IsNullOrEmpty(version));
        if (change == Disable)
        {
            return async () =>
            {
                using var response = await test.CatalogueAsync(HttpMethod.Post, path, DisableReason, version);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            };
        }
        using var accepted = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, version);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var code = await ReadMailboxAsync(test, token);
        return async () =>
        {
            await using var scope = test.Environment.IssuerServices.CreateAsyncScope();
            Assert.True(await scope.ServiceProvider.GetRequiredService<RecoveryRedemption>().CompleteAsync(code, NextPassword, token));
        };
    }

    /// <summary>Starts the production mail worker against its loopback test mailbox and returns only the original delivered proof to the native redeemer.</summary>
    private static async Task<string> ReadMailboxAsync(ApplicationHttpFixture test, CancellationToken token)
    {
        using var mailbox = new RecoveryMailbox();
        var relay = mailbox.Start(test.Environment.Profile.Issuer);
        using var bounded = CancellationTokenSource.CreateLinkedTokenSource(token);
        bounded.CancelAfter(Delivery);
        var delivery = mailbox.ReceiveAsync(bounded.Token);
        await RecoveryDispatchEvidence.DrainAsync(test, relay, test.Environment.Issuer.Account.Journey.Clock, bounded.Token);
        return await delivery;
    }

    /// <summary>Separates native admission restrictions from ordinary custom membership and proves audit faults do not issue or replace a session.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OrdinaryCredentialCandidates_When_EligibilityOrAdmissionAuditFails_Then_NoSessionOrUnrelatedGrantChanges(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var pilot = await BrowserPilotClient.CreateAsync();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, pilot: pilot, clock: new FactorClock(TimeProvider.System),
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        await OrdinarySessionCandidates.RequireProtectedAsync(host);
        const string Owner = "ordinary-audit-owner";
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        var grants = await OrdinarySessionCandidates.CreateGrantsAsync(host, id);
        using var browser = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        await RequireFailedStartAsync(browser, fault, Owner);
        await OrdinarySessionCandidates.RequireCountsAsync(host, id, 0, 0);
        await browser.SignInAsync(Owner, Password);
        using var original = browser.Snapshot(host.Profile.Issuer);
        await RequireFailedStartAsync(browser, fault, Owner);
        await original.RequireHomeAsync(Owner);
        await OrdinarySessionCandidates.RequireCountsAsync(host, id, 1, 1);
        using var signedOut = await browser.PostAsync(OrdinarySessionBrowser.Logout, await browser.FormAsync(OrdinarySessionBrowser.Logout));
        Assert.Equal(HttpStatusCode.OK, signedOut.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(signedOut, SignedOut));
        await original.RequireUnavailableAsync();
        await OrdinarySessionCandidates.RequireGrantsAsync(host, grants);
    }

    /// <summary>Arms only the successful admission audit and requires a sanitized unavailable result before releasing the fixture fault.</summary>
    private static async Task RequireFailedStartAsync(OrdinarySessionBrowser browser, AccountEditorAuditFault fault, string name)
    {
        var count = fault.Fired;
        var fields = await browser.FormAsync(OrdinarySessionBrowser.Login);
        fields.Add(UsernameField, name);
        fields.Add(PasswordField, Password);
        fault.ArmedEvent = Started;
        try
        {
            using var response = await browser.PostAsync(OrdinarySessionBrowser.Login, fields);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            Assert.Equal(count + 1, fault.Fired);
            Assert.False(response.Headers.TryGetValues(SetCookie, out var cookies) && cookies.Any(value => value.StartsWith(OrdinarySessionBrowser.CookieName + CookieAssignment, StringComparison.Ordinal)));
        }
        finally { fault.ArmedEvent = null; }
    }
}
