using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AuthenticatorEvidence;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks the ordinary owner boundary with independent HTTPS issuers and native provider transactions.</summary>
[Collection("administrator-bootstrap")]
public sealed class OrdinaryAuthenticatorHttpTests(BootstrapFixture fixture)
{
    private const string Enrolled = "OrdinaryAuthenticatorEnrolled", Replaced = "OrdinaryAuthenticatorReplaced";
    private const string Started = "OrdinarySessionStarted", Recovered = "OrdinaryAuthenticatorRecovered";
    private const string Regenerated = "OrdinaryRecoveryCodesRegenerated";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>Proves rollback, exact session binding, replay rejection and single-winner sign-in on two replicas.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnOrdinaryAccount_When_EnrollingAndSigningIn_Then_OnlyOneReplicaAcceptsTheProof(string provider)
    {
        var fault = new AccountEditorAuditFault();
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: clock,
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(host.Issuer.Account.Journey, provider, host.Profile.Registration,
            host.Profile.ClientUri, endpoint, recovery: true);
        var origin = host.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(endpoint.Address, origin);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        await first.SignInAsync(Owner, Credential);
        await second.SignInAsync(Owner, Credential);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var (seed, original) = await EnrollAsync(first, second, db, clock, id, fault);
        await second.RequireUnavailableAsync();
        await first.RequireAnonymousAsync();
        var form = await BeginAsync(first);
        Assert.False(await FinishAsync(first, form, original));
        var next = Fresh(seed, original);
        fault.ArmedEvent = Started;
        using var failed = await first.PostAsync(Verify, new(form)
        {
            [Code] = next
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        fault.ArmedEvent = null;
        await first.RequireAnonymousAsync();
        await RaceAsync(first, origin, endpoint.Address, form, next);
        var audits = db.Set<SecurityAuditIntent>().Where(row => row.TargetId == id);
        Assert.Single(await audits.Where(row => row.Event == Enrolled).ToArrayAsync(Token));
        const int ExpectedSessions = 3;
        Assert.Equal(ExpectedSessions, await audits.CountAsync(row => row.Event == Started, Token));
    }

    /// <summary>Exercises the antiforgery, setup deadline, password, enrollment proof and storage boundaries.</summary>
    private static async Task<(string, string)> EnrollAsync(OrdinarySessionBrowser first, OrdinarySessionBrowser second,
        PlatformDbContext db, FactorClock clock, string id, AccountEditorAuditFault fault)
    {
        var (_, expired) = await SetupAsync(first, Manage);
        clock.Now += Lifetime;
        await ChangeAsync(first, Manage, expired, success: false);
        var (seed, form) = await SetupAsync(first, Manage);
        const int Limit = 120;
        var now = clock.Now.ToUnixTimeSeconds();
        await db.Set<OrdinarySignInWindow>().ExecuteUpdateAsync(update => update.SetProperty(row => row.StartedAt, now)
            .SetProperty(row => row.Attempts, Limit), Token);
        await ChangeAsync(first, Manage, form, false);
        clock.Now = clock.Now.AddMinutes(1);
        var foreign = await second.FormAsync(Manage);
        await ChangeAsync(second, Manage, new(form)
        {
            [OrdinarySessionBrowser.Proof] = foreign[OrdinarySessionBrowser.Proof]
        }, false);
        var forged = new Dictionary<string, string>(form);
        forged.Remove(OrdinarySessionBrowser.Proof);
        using var denied = await first.PostAsync(Manage, forged);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        await ChangeAsync(first, Manage, new(form)
        {
            [Password] = Owner
        }, false);
        await ChangeAsync(first, Manage, new(form)
        {
            [Code] = FactorOracle.InvalidCode(seed)
        }, false);
        fault.ArmedEvent = Enrolled;
        using var interrupted = await first.PostAsync(Manage, form);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, interrupted.StatusCode);
        fault.ArmedEvent = null;
        Assert.False(await db.UserTokens.AnyAsync(row => row.UserId == id, Token));
        Assert.False(await db.Users.AnyAsync(row => row.Id == id && row.TwoFactorEnabled, Token));
        await first.RequireHomeAsync(Owner);
        var backups = await ChangeAsync(first, Manage, form);
        var stored = await db.UserTokens.Where(row => row.UserId == id).Select(row => row.Value).SingleAsync(Token);
        Assert.True(stored is not null && !stored.Contains(seed, StringComparison.Ordinal) &&
            backups.All(code => !stored.Contains(code, StringComparison.Ordinal)));
        return (seed, form[Code]);
    }

    /// <summary>Clones just the pending challenge and obtains fresh independent antiforgery proof for the second issuer.</summary>
    private static async Task RaceAsync(OrdinarySessionBrowser first, Uri origin, Uri endpoint, Dictionary<string, string> form, string code)
    {
        using var second = first.CopyChallenge(endpoint);
        var other = await second.FormAsync(Verify);
        var results = await Task.WhenAll(FinishAsync(first, form, code), FinishAsync(second, other, code));
        Assert.Single(results, accepted => accepted);
        var owner = results[0] ? first : second;
        await owner.RequireHomeAsync(Owner);
        await (results[0] ? second : first).RequireAnonymousAsync();
        using var fresh = new OrdinarySessionBrowser(origin, origin);
        Assert.False(await FinishAsync(fresh, await BeginAsync(fresh), code));
    }

    /// <summary>Recovers with a backup only after password proof and new app verification, without granting a session.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ALostDevice_When_RecoveryCommits_Then_OnlyTheNewAppAndCodesSurvive(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System),
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        var host = test.Environment;
        var origin = host.Profile.Issuer;
        using var browser = new OrdinarySessionBrowser(origin, origin);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        await browser.SignInAsync(Owner, Credential);
        var (oldSeed, enrollment) = await SetupAsync(browser, Manage);
        var codes = await ChangeAsync(browser, Manage, enrollment);
        await BeginAsync(browser);
        var (seed, replacement) = await SetupAsync(browser, Recover);
        replacement[Proof] = codes[0];
        await RequireRecoveryAsync(browser, origin, replacement, seed, codes, fault);
        var login = await BeginAsync(browser);
        var (_, attempt) = await SetupAsync(browser, Recover);
        await ChangeAsync(browser, Recover, new(attempt)
        {
            [Proof] = codes[1]
        }, false);
        Assert.False(await FinishAsync(browser, login, Foreign(oldSeed, seed)));
        var accepted = Fresh(seed, replacement[Code]);
        Assert.True(await FinishAsync(browser, login, accepted));
        await browser.RequireHomeAsync(Owner);
        await RequireAuditAsync(host, id, Recovered);
        await RequireResetAsync(test, browser, id, seed, accepted, replacement[Code]);
    }

    /// <summary>Proves a rejected new app and audit failure preserve the code, and replay cannot redisclose the installed key.</summary>
    private static async Task RequireRecoveryAsync(OrdinarySessionBrowser browser, Uri origin, Dictionary<string, string> replacement,
        string seed, string[] codes, AccountEditorAuditFault fault)
    {
        await ChangeAsync(browser, Recover, new(replacement)
        {
            [Code] = FactorOracle.InvalidCode(seed)
        }, false);
        fault.ArmedEvent = Recovered;
        using var failure = await browser.PostAsync(Recover, replacement);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failure.StatusCode);
        fault.ArmedEvent = null;
        using var copy = browser.CopyChallenge(origin);
        var copyForm = await copy.FormAsync(Recover);
        var newCodes = await ChangeAsync(browser, Recover, replacement);
        Assert.Empty(newCodes.Intersect(codes));
        await browser.RequireAnonymousAsync();
        await ChangeAsync(copy, Recover, new(replacement)
        {
            [OrdinarySessionBrowser.Proof] = copyForm[OrdinarySessionBrowser.Proof]
        }, false);
    }

    /// <summary>An administrator-assisted password change revokes both complete and partial sessions without removing the app.</summary>
    internal static async Task RequireResetAsync(ApplicationHttpFixture test, OrdinarySessionBrowser signedIn, string id, string seed, params string[] used)
    {
        const string Suffix = "/recovery-requests", Separator = "/", Confirm = """{"confirmed":true}""";
        var origin = test.Environment.Profile.Issuer;
        using var browser = new OrdinarySessionBrowser(origin, origin);
        var partial = await BeginAsync(browser);
        var path = UserDirectoryData.ApiCollection + Separator + id + Suffix;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        using var receipt = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, review.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        var code = await ResetEvidence.ReceiveAsync(test.Environment, ResetEvidence.AdminPath);
        await ResetEvidence.RequireAdministratorAsync(browser, code);
        await signedIn.RequireUnavailableAsync();
        var fresh = Fresh(seed, used);
        Assert.False(await FinishAsync(browser, partial, fresh));
        await browser.SignInAsync(Owner, Credential, accepted: false);
        Assert.True(await FinishAsync(browser, await BeginAsync(browser, ResetEvidence.New), fresh));
        await browser.RequireHomeAsync(Owner);
    }

    /// <summary>Requires fresh proof to regenerate codes and replace the app. Each action invalidates the previous access.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AConnectedApp_When_TheOwnerRotatesCredentials_Then_FreshProofAndSessionRevocationAreRequired(string provider)
    {
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true);
        var origin = host.Profile.Issuer;
        using var browser = new OrdinarySessionBrowser(origin, origin);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        await browser.SignInAsync(Owner, Credential);
        var (seed, enrollment) = await SetupAsync(browser, Manage);
        var original = await ChangeAsync(browser, Manage, enrollment);
        var first = Fresh(seed, enrollment[Code]);
        Assert.True(await FinishAsync(browser, await BeginAsync(browser), first));
        using var prior = browser.Snapshot(origin);
        var (_, refresh) = await SetupAsync(browser, Codes);
        await ChangeAsync(browser, Codes, new(refresh)
        {
            [Proof] = first
        }, false);
        refresh[Proof] = Fresh(seed, first, enrollment[Code]);
        var fresh = await ChangeAsync(browser, Codes, refresh);
        Assert.Empty(original.Intersect(fresh));
        await prior.RequireUnavailableAsync();
        await RequireAuditAsync(host, id, Regenerated);
        var login = await BeginAsync(browser);
        var (_, lost) = await SetupAsync(browser, Recover);
        await ChangeAsync(browser, Recover, new(lost)
        {
            [Proof] = original[0]
        }, false);
        Assert.False(await FinishAsync(browser, login, refresh[Proof]));
        var current = await NextAsync(seed, enrollment[Code], first, refresh[Proof]);
        Assert.True(await FinishAsync(browser, login, current));
        // Wait for an unused current proof before starting the time-limited replacement ceremony.
        var proof = await NextAsync(seed, enrollment[Code], first, refresh[Proof], current);
        var (replacement, form) = await SetupAsync(browser, Manage);
        form[Proof] = proof;
        var rotated = await ChangeAsync(browser, Manage, form);
        Assert.Empty(rotated.Intersect(fresh));
        await RequireAuditAsync(host, id, Replaced);
        Assert.True(await FinishAsync(browser, await BeginAsync(browser), Fresh(replacement, form[Code])));
        await browser.RequireHomeAsync(Owner);
    }

    /// <summary>Exercises exact challenge expiry, supersession, native failure accounting, and existing reset restrictions.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnEnrolledOwner_When_PasswordProofIsRepeated_Then_TheChallengeExpiresAndFailuresStillLock(string provider)
    {
        const int Failures = 5;
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, resetKey: ResetEvidence.Key(), clock: clock);
        using var browser = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        await browser.SignInAsync(Owner, Credential);
        var (seed, form) = await SetupAsync(browser, Manage);
        await ChangeAsync(browser, Manage, form);
        var expired = await BeginAsync(browser);
        clock.Now += Lifetime;
        Assert.False(await FinishAsync(browser, expired, Fresh(seed, form[Code])));
        await BeginAsync(browser);
        using var stale = browser.CopyChallenge(host.Profile.Issuer);
        var old = await stale.FormAsync(Verify);
        await BeginAsync(browser);
        Assert.False(await FinishAsync(stale, old, Fresh(seed, form[Code])));
        await ResetEvidence.RequestAsync(browser, Owner);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, Token));
        await RequireCurrentAsync(browser, db, id, seed, form[Code]);
        for (var attempt = 0; attempt < Failures; attempt++)
        {
            Assert.False(await FinishAsync(browser, await BeginAsync(browser), FactorOracle.InvalidCode(seed)));
        }
        Assert.True(await db.Users.AnyAsync(row => row.Id == id && row.LockoutEnd != null, Token));
        await browser.SignInAsync(Owner, Credential, accepted: false);
        await browser.RequireAnonymousAsync();
    }

    /// <summary>Rejects malformed proof forms, changed credential generations and password-only admission with retained factor storage.</summary>
    private static async Task RequireCurrentAsync(OrdinarySessionBrowser browser, PlatformDbContext db, string id, string seed, string used)
    {
        const string Extra = "ReturnUrl";
        var form = await BeginAsync(browser);
        var proof = Fresh(seed, used);
        using var forged = await browser.PostAsync(Verify, new()
        {
            [Code] = proof
        });
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var overposted = await browser.PostAsync(Verify, new(form)
        {
            [Code] = proof,
            [Extra] = Manage
        });
        Assert.Equal(HttpStatusCode.BadRequest, overposted.StatusCode);
        var owner = db.Users.Where(row => row.Id == id);
        var stamp = Guid.NewGuid().ToString();
        await owner.ExecuteUpdateAsync(update => update.SetProperty(row => row.SecurityStamp, stamp), Token);
        Assert.False(await FinishAsync(browser, form, proof));
        await owner.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, false), Token);
        await browser.SignInAsync(Owner, Credential, accepted: false);
        await ResetEvidence.RequestAsync(browser, Owner);
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, Token));
        await owner.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, true), Token);
    }

    /// <summary>Uses the current native window without accepting a previously submitted numeric value.</summary>
    private static async Task<string> NextAsync(string seed, params string[] used)
    {
        const int Windows = 4, Offset = -1;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var value = Enumerable.Range(Offset, Windows).Select(offset => FactorOracle.Code(seed, now + offset * FactorOracle.StepSeconds))
            .LastOrDefault(code => !used.Contains(code, StringComparer.Ordinal));
        if (value is not null)
        {
            return value;
        }
        await Task.Delay(TimeSpan.FromSeconds(FactorOracle.StepSeconds), Token);
        return Fresh(seed, used);
    }

    /// <summary>Excludes an accidental decimal collision between the original and new authenticator apps.</summary>
    private static string Foreign(string prior, string seed)
    {
        const int Offset = -4, Windows = 9;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var excluded = Enumerable.Range(Offset, Windows).Select(offset => FactorOracle.Code(seed, now + offset * FactorOracle.StepSeconds));
        return Fresh(prior, excluded.ToArray());
    }

    /// <summary>Requires a single committed sanitized change for the original subject.</summary>
    internal static async Task RequireAuditAsync(BrowserHttpsFixture host, string id, string action)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var audit = await db.Set<SecurityAuditIntent>().SingleAsync(row => row.TargetId == id && row.Event == action, Token);
        Assert.Equal(id, audit.ActorId);
    }
}
