using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.ResetEvidence;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises ordinary self-service password reset against native Identity, SMTP and two issuer roots.</summary>
[Collection("administrator-bootstrap")]
public sealed class SelfServiceResetHttpTests(BootstrapFixture fixture)
{
    private const string Requested = "SelfServiceResetRequested", Completed = "UserPasswordRecovered";
    private const string Missing = "missing.reset.owner", Other = "other@example.test", Wrong = "incorrect";
    private const string Query = "?returnUrl=/", Extra = "UserId";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>Checks transactional audits, existing session survival until commit and single-winner redemption on two issuers.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_PublicRecovery_When_TwoIssuersRedeem_Then_OnlyTheCommittedResetEndsAccess(string provider)
    {
        var key = Key();
        var fault = new AccountEditorAuditFault();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, resetKey: key,
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await PeerAsync(host, endpoint, provider, key);
        using var first = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        using var second = new OrdinarySessionBrowser(endpoint.Address, host.Profile.Issuer);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Name);
        var grants = await OrdinarySessionCandidates.CreateGrantsAsync(host, id);
        await first.SignInAsync(Name, Old);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await RequireRequestAsync(db, first, fault);
        await RequestAsync(second);
        await first.RequireHomeAsync(Name);
        using var mailbox = new RecoveryMailbox();
        using var suspended = Consumer(host, mailbox, enabled: false);
        Assert.False(await suspended.DispatchAsync(Token));
        var code = await ReceiveAsync(host);
        await RequireBindingAsync(db, first, id, code);
        await RequireRejectionsAsync(first, code, fault);
        await first.RequireHomeAsync(Name);
        await OrdinarySessionCandidates.RequireGrantsAsync(host, grants);
        var results = await Task.WhenAll(CompleteAsync(first, code), CompleteAsync(second, code));
        Assert.Single(results, changed => changed);
        Assert.False(await CompleteAsync(second, code));
        await first.RequireUnavailableAsync();
        await OrdinarySessionCandidates.RequireGrantsAsync(host, grants, id);
        await second.RequireAnonymousAsync();
        await second.SignInAsync(Name, Old, accepted: false);
        await second.SignInAsync(Name, New);
        await RequireAuditsAsync(db, id);
        await RequireCooldownAsync(host, db, second, id);
    }

    /// <summary>Links exactly one initiation to one completion with the same correlation identifier.</summary>
    private static async Task RequireAuditsAsync(PlatformDbContext db, string id)
    {
        var audits = db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.TargetId == id);
        var started = await audits.SingleAsync(row => row.Event == Requested, Token);
        var completed = await audits.SingleAsync(row => row.Event == Completed, Token);
        Assert.Equal(started.CorrelationId, completed.CorrelationId);
    }

    /// <summary>Requires a valid form and a matching stored address, including during an interrupted audit.</summary>
    private static async Task RequireRequestAsync(PlatformDbContext db, OrdinarySessionBrowser browser, AccountEditorAuditFault fault)
    {
        var form = new Dictionary<string, string> { [Username] = Name, [Email] = RecoveryMailbox.Address };
        using var forged = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        form[OrdinarySessionBrowser.Proof] = (await browser.FormAsync(Start))[OrdinarySessionBrowser.Proof];
        form[Extra] = Missing;
        using var overposted = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.BadRequest, overposted.StatusCode);
        await RequestAsync(browser, Missing);
        await RequestAsync(browser, Name, Other);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(Token));
        fault.ArmedEvent = Requested;
        await RequestAsync(browser);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(Token));
        Assert.False(await db.Set<ResetCooldown>().AnyAsync(Token));
        Assert.False(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.Event == Requested, Token));
        await RequestAsync(browser, Name.ToUpperInvariant(), RecoveryMailbox.Address.ToUpperInvariant());
    }

    /// <summary>Proves a rejected form, wrong purpose, short password and audit failure leave the original code usable.</summary>
    private static async Task RequireRejectionsAsync(OrdinarySessionBrowser browser, string code, AccountEditorAuditFault fault)
    {
        const string AdminCode = "code", AdminPassword = "password", Denied = "The reset could not be completed.";
        var admin = await browser.FormAsync(AdminPath);
        admin[AdminCode] = code;
        admin[AdminPassword] = New;
        using var rejected = await browser.PostAsync(AdminPath, admin);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(rejected, Denied));
        var form = new Dictionary<string, string> { [Code] = code, [Password] = New };
        using var forged = await browser.PostAsync(Finish, form);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        Assert.False(await CompleteAsync(browser, code, Wrong));
        Assert.False(await CompleteAsync(browser, code[..^1] + (code[^1] == 'A' ? 'B' : 'A')));
        form[OrdinarySessionBrowser.Proof] = (await browser.FormAsync(Finish))[OrdinarySessionBrowser.Proof];
        fault.ArmedEvent = Completed;
        using var failed = await browser.PostAsync(Finish, form);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        fault.ArmedEvent = null;
        const int Faults = 2;
        Assert.Equal(Faults, fault.Fired);
    }

    /// <summary>Rechecks exclusivity at all three stages and allows reset during a temporary lock without unlocking the account.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ChangingOwnership_When_ProofIsUsed_Then_ExclusivityAndOriginalLockAreEnforced(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, resetKey: Key(), clock: clock);
        using var browser = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Name);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await RequireIneligibleAsync(db, browser, id);
        await RequireMailboxAsync(host, browser, db, clock);
        await RequestAsync(browser);
        var expired = await ReceiveAsync(host);
        clock.Now += Lifetime;
        Assert.False(await CompleteAsync(browser, expired));
        var users = db.Users.Where(row => row.Id == id);
        var until = clock.Now.AddHours(1);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, until), Token);
        await RequestAsync(browser);
        var code = await ReceiveAsync(host);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, true), Token);
        Assert.False(await CompleteAsync(browser, code));
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, false), Token);
        Assert.True(await CompleteAsync(browser, code));
        Assert.Equal(until.ToUnixTimeSeconds(), (await users.Select(row => row.LockoutEnd).SingleAsync(Token))!.Value.ToUnixTimeSeconds());
        await browser.SignInAsync(Name, New, accepted: false);
        await users.ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, (DateTimeOffset?)null), Token);
        await browser.SignInAsync(Name, New);
        clock.Now += Lifetime;
        using var visitor = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        await RequireClosedAsync(db, visitor, id);
    }

    /// <summary>A disabled, unconfirmed holder still prevents public initiation, delivery or use of an earlier proof.</summary>
    private static async Task RequireMailboxAsync(BrowserHttpsFixture host, OrdinarySessionBrowser browser, PlatformDbContext db, FactorClock clock)
    {
        await RequestAsync(browser);
        var code = await ReceiveAsync(host);
        var other = await OrdinarySessionEvidence.SeedAsync(host, Missing, Old, RecoveryMailbox.Address.ToUpperInvariant());
        var holder = db.Users.Where(row => row.Id == other);
        var normalized = RecoveryMailbox.Address.ToUpperInvariant();
        await holder.ExecuteUpdateAsync(update => update.SetProperty(row => row.IsEnabled, false), Token);
        Assert.False(await CompleteAsync(browser, code));
        clock.Now += Lifetime;
        await RequestAsync(browser);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.ExpiresAt > clock.Now.ToUnixTimeSeconds(), Token));
        await holder.ExecuteUpdateAsync(update => update.SetProperty(row => row.NormalizedEmail, (string?)null).SetProperty(row => row.Email, (string?)null), Token);
        await RequestAsync(browser);
        await holder.ExecuteUpdateAsync(update => update.SetProperty(row => row.NormalizedEmail, normalized).SetProperty(row => row.Email, RecoveryMailbox.Address), Token);
        using var mailbox = new RecoveryMailbox();
        using var worker = Consumer(host, mailbox, enabled: true);
        Assert.True(await worker.DispatchAsync(Token));
        Assert.True(await db.Set<RecoveryRequest>().AllAsync(row => row.Consumed && row.Verifier == null, Token));
        await holder.ExecuteUpdateAsync(update => update.SetProperty(row => row.NormalizedEmail, (string?)null).SetProperty(row => row.Email, (string?)null), Token);
        clock.Now += Lifetime;
    }

    /// <summary>Exercises shared request and completion counters, malformed submissions and worker restart.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OneRemainingSlot_When_ReplicasCompete_Then_OnlyOneSubmissionIsAdmitted(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        var key = Key();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, resetKey: key, clock: clock);
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await PeerAsync(host, endpoint, provider, key);
        using var first = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        using var second = new OrdinarySessionBrowser(endpoint.Address, host.Profile.Issuer);
        await OrdinarySessionCandidates.SeedAsync(host, Name);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await SetLastSlotsAsync(db, clock);
        using var invalid = await first.PostAsync(Start + Query, await first.FormAsync(Start));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await RequestAsync(second);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(Token));
        await SetLastSlotsAsync(db, clock);
        var (code, otherCode) = await RaceRequestsAsync(host, db, clock, first, second);
        await SetLastSlotsAsync(db, clock);
        using var rejected = await second.PostAsync(Finish + Query, await second.FormAsync(Finish));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.False(await CompleteAsync(first, code));
        await RequireSuspendedAsync(host, provider);
        await SetLastSlotsAsync(db, clock);
        var changes = await Task.WhenAll(CompleteAsync(first, code), CompleteAsync(second, otherCode));
        Assert.Single(changes, changed => changed);
        const int Last = 120;
        Assert.Equal(Last, await db.Set<PublicRequestWindow>().Where(row => row.Id == PublicRequestWindow.ResetFinish)
            .Select(row => row.Attempts).SingleAsync(Token));
    }

    /// <summary>Races independent owners, then obtains the other proof after rollover so coalescing cannot mask over-admission.</summary>
    private static async Task<(string, string)> RaceRequestsAsync(BrowserHttpsFixture host, PlatformDbContext db, FactorClock clock,
        OrdinarySessionBrowser first, OrdinarySessionBrowser second)
    {
        const int Last = 30;
        var other = await OrdinarySessionCandidates.SeedAsync(host, Missing);
        await db.Users.Where(row => row.Id == other).ExecuteUpdateAsync(update => update.SetProperty(row => row.Email, Other)
            .SetProperty(row => row.NormalizedEmail, Other.ToUpperInvariant()), Token);
        await Task.WhenAll(RequestAsync(first), RequestAsync(second, Missing, Other));
        Assert.Equal(Last, await db.Set<PublicRequestWindow>().Where(row => row.Id == PublicRequestWindow.ResetStart)
            .Select(row => row.Attempts).SingleAsync(Token));
        var winner = await db.Set<RecoveryRequest>().AsNoTracking().SingleAsync(Token);
        var alternate = winner.UserId == other;
        var now = clock.Now;
        var code = await RestartAsync(host, db, clock, alternate ? Other : RecoveryMailbox.Address);
        clock.Now = now.AddMinutes(1);
        var next = alternate ? RecoveryMailbox.Address : Other;
        await RequestAsync(second, alternate ? Name : Missing, next);
        return (code, await ReceiveAsync(host, recipient: next));
    }

    /// <summary>Leaves one slot per reset form and preserves the unrelated registration windows.</summary>
    private static async Task SetLastSlotsAsync(PlatformDbContext db, FactorClock clock)
    {
        const int StartCount = 29, FinishCount = 119;
        var now = clock.Now.ToUnixTimeSeconds();
        var windows = db.Set<PublicRequestWindow>();
        await windows.Where(row => row.Id == PublicRequestWindow.ResetStart || row.Id == PublicRequestWindow.ResetFinish)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.StartedAt, now)
                .SetProperty(row => row.Attempts, row => row.Id == PublicRequestWindow.ResetStart ? StartCount : FinishCount), Token);
    }

    /// <summary>Interrupts delivery and retries with the same mail key, proof and original expiry.</summary>
    private static async Task<string> RestartAsync(BrowserHttpsFixture host, PlatformDbContext db, FactorClock clock, string address)
    {
        const int Seconds = 25;
        var requests = db.Set<RecoveryRequest>().AsNoTracking();
        var initial = await requests.SingleAsync(Token);
        using var mailbox = new RecoveryMailbox();
        using var interrupted = Consumer(host, mailbox, enabled: true);
        mailbox.Stop();
        await Assert.ThrowsAnyAsync<System.Net.Mail.SmtpException>(() => interrupted.DispatchAsync(Token));
        var claimed = await requests.SingleAsync(Token);
        Assert.Equal((initial.Id, initial.ExpiresAt, 1), (claimed.Id, claimed.ExpiresAt, claimed.Attempts));
        clock.Now = DateTimeOffset.FromUnixTimeSeconds(claimed.NextAttemptAt);
        using var restarted = Consumer(host, mailbox, enabled: true);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(Seconds));
        var inbox = mailbox.ReceiveAsync(deadline.Token, new Uri(host.Profile.Issuer, Finish), address);
        Assert.True(await restarted.DispatchAsync(deadline.Token));
        var delivered = await requests.SingleAsync(Token);
        Assert.True(delivered.Delivered && delivered.Verifier == claimed.Verifier);
        Assert.Equal(initial.ExpiresAt, delivered.ExpiresAt);
        return await inbox;
    }

    /// <summary>Even a valid issuer antiforgery cookie cannot activate a suspended route.</summary>
    private static async Task RequireSuspendedAsync(BrowserHttpsFixture host, string provider)
    {
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await PeerAsync(host, endpoint, provider, null);
        using var browser = new OrdinarySessionBrowser(endpoint.Address, host.Profile.Issuer);
        var form = await browser.FormAsync(OrdinarySessionBrowser.Login);
        foreach (var path in new[] { Start, Finish })
        {
            using var denied = await browser.PostAsync(path, form);
            Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        }
    }

    /// <summary>Only a committed administrator request can supersede a delivered public code.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_DeliveredPublicProof_When_AnAdministratorIntervenes_Then_PriorityRequiresCommit(string provider)
    {
        const string Suffix = "/recovery-requests", Separator = "/", Confirm = """{"confirmed":true}""", Event = "UserRecoveryRequested";
        var fault = new AccountEditorAuditFault();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, recovery: true, resetKey: Key(),
            clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        var host = test.Environment;
        using var browser = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Name);
        var path = UserDirectoryData.ApiCollection + Separator + id + Suffix;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        var version = review.Headers.ETag!.ToString();
        await RequestAsync(browser);
        var code = await ReceiveAsync(host);
        fault.ArmedEvent = Event;
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, path, Confirm, version), HttpStatusCode.ServiceUnavailable);
        fault.ArmedEvent = null;
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.True(await db.Set<RecoveryRequest>().AnyAsync(row => row.SelfService && row.Delivered && !row.Consumed, Token));
        Assert.True(await CompleteAsync(browser, code));
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, path, Confirm, version), HttpStatusCode.PreconditionFailed);
        using var refreshed = await test.CatalogueAsync(HttpMethod.Get, path);
        await db.Set<ResetCooldown>().ExecuteDeleteAsync(Token);
        await RequestAsync(browser);
        code = await ReceiveAsync(host);
        using var receipt = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, refreshed.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.False(await CompleteAsync(browser, code));
        await db.Set<ResetCooldown>().ExecuteDeleteAsync(Token);
        await RequestAsync(browser);
        var replacement = await ReceiveAsync(host, AdminPath);
        Assert.False(await CompleteAsync(browser, replacement));
        await RequireAdministratorAsync(browser, replacement);
    }

    /// <summary>Completes the higher-priority reset through the independent administrator-assisted form.</summary>
    private static async Task RequireAdministratorAsync(OrdinarySessionBrowser browser, string replacement)
    {
        const string AdminCode = "code", AdminPassword = "password", Success = "Your password was changed.";
        var form = await browser.FormAsync(AdminPath);
        form[AdminCode] = replacement;
        form[AdminPassword] = New;
        using var result = await browser.PostAsync(AdminPath, form);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(result, Success));
    }

    /// <summary>Shares one canonical origin and provider across independent host instances.</summary>
    private static Task<BrowserIssuerHost> PeerAsync(BrowserHttpsFixture host, BrowserHttpsEndpoint endpoint, string provider, string? key) =>
        BrowserIssuerHost.CreateHttpsAsync(host.Issuer.Account.Journey, provider, host.Profile.Registration, host.Profile.ClientUri,
            endpoint, recovery: true, resetKey: key);
}
