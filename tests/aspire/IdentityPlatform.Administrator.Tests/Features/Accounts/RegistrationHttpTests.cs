using System.Net;
using System.Security.Cryptography;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Features.Registration;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises public creation over actual HTTPS and SMTP with independent issuer processes sharing a provider.</summary>
[Collection("administrator-bootstrap")]
public sealed class RegistrationHttpTests(BootstrapFixture fixture)
{
    internal const string Start = "/account/register", Finish = "/account/register/complete";
    internal const string Owner = "new.public.owner", Password = "Synthetic-Registration-Only-24!";
    private const string Email = "Email", Code = "Code", Name = "Username", Secret = "Password", Role = "Role";
    private const string Check = "Check your email", Created = "Account created", Invalid = "Check your code", Credentials = "Choose an available username";
    private const string Requested = "RegistrationRequested", Completed = "RegistrationCompleted", Taken = "existing.user";
    private const string Alternative = "other.public.owner";
    private const string Another = "another@example.test";
    private const int LeaseSeconds = 45, CompletionIndex = 1;
    private const int MaximumLength = 256, KeyBytes = 32, DeadlineSeconds = 30;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Requires atomic request and completion audit, proof retry after validation, and exactly one winner on concurrent redemption.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_OneRegistrationCode_When_TwoIssuersComplete_Then_OneOrdinaryUserAndAuditCommit(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        var key = NewKey();
        var fault = new AccountEditorAuditFault();
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, registrationKey: key, clock: clock,
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var endpoint = new BrowserHttpsEndpoint();
        await using var replica = await BrowserIssuerHost.CreateHttpsAsync(issuer.Issuer.Account.Journey, provider,
            issuer.Profile.Registration, issuer.Profile.ClientUri, endpoint, recovery: true, registrationKey: key);
        var origin = issuer.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(endpoint.Address, origin);
        await OrdinarySessionEvidence.SeedAsync(issuer, Taken, Password);
        await RequireRequestAsync(issuer, first, fault);
        await RequestAsync(second, RecoveryMailbox.Address.ToUpperInvariant());
        var code = await ReceiveAsync(issuer, clock);
        var fields = await CompletionAsync(first, code);
        await RequireRejectionsAsync(first, fields, fault);
        var other = await CompletionAsync(second, code);
        other[Name] = Alternative;
        clock.Now += Lifetime - TimeSpan.FromSeconds(1);
        var results = await Task.WhenAll(SubmitAsync(first, fields), SubmitAsync(second, other));
        Assert.Single(results, accepted => accepted);
        Assert.False(await SubmitAsync(first, fields));
        var winner = results[0] ? Owner : Alternative;
        await RequireAccountAsync(issuer, winner);
        const int FaultCount = 2;
        Assert.Equal(FaultCount, fault.Fired);
        await first.RequireAnonymousAsync();
        await first.SignInAsync(winner, fields[Secret]);
        await first.RequireIsolatedAccountAsync(winner, fields[Secret]);
        await RequestAsync(second, RecoveryMailbox.Address);
        await RequireAccountAsync(issuer, winner);
    }

    /// <summary>Checks exact expiry, interrupted mail, a profile assigned after dispatch and eligible-address suppression before dispatch.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_PendingRegistration_When_TheAddressIsTakenOrProofExpires_Then_NoAccountIsClaimed(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, registrationKey: NewKey(), clock: clock);
        using var browser = new OrdinarySessionBrowser(issuer.Profile.Issuer, issuer.Profile.Issuer);
        await RequestAsync(browser, RecoveryMailbox.Address);
        var expired = await ReceiveAsync(issuer, clock, interrupt: true);
        clock.Now += Lifetime - TimeSpan.FromSeconds(LeaseSeconds);
        Assert.False(await SubmitAsync(browser, await CompletionAsync(browser, expired)));
        await RequestAsync(browser, RecoveryMailbox.Address);
        var fresh = await ReceiveAsync(issuer, clock);
        Assert.True(expired != fresh);
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var holder = new PlatformUser { UserName = Taken, Email = RecoveryMailbox.Address.ToUpperInvariant(), IsEnabled = false };
        Assert.True((await manager.CreateAsync(holder)).Succeeded);
        Assert.False(await SubmitAsync(browser, await CompletionAsync(browser, fresh)));
        clock.Now += Lifetime;
        await RequestAsync(browser, RecoveryMailbox.Address);
        Assert.False(await db.Set<RegistrationRequest>().AnyAsync(row => row.ExpiresAt > clock.Now.ToUnixTimeSeconds(), Token));
        var saved = await db.Users.AsNoTracking().SingleAsync(row => row.Id == holder.Id, Token);
        Assert.True(!saved.IsEnabled && !saved.EmailConfirmed && saved.PasswordHash is null);
        Assert.False(await db.Users.AnyAsync(row => row.UserName == Owner, Token));
    }

    /// <summary>Requires the disabled issuer to hide both forms and active peers to honor the shared deployment limits.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_RegistrationLimits_When_PeersReachCapacity_Then_OnlyANewWindowRestoresAdmission(string provider)
    {
        const int Requests = 30, Completions = 120;
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        var key = NewKey();
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, registrationKey: key, clock: clock);
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(issuer.Issuer.Account.Journey, provider,
            issuer.Profile.Registration, issuer.Profile.ClientUri, endpoint, recovery: true, registrationKey: key);
        var origin = issuer.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(endpoint.Address, origin);
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var windows = await db.Set<PublicRequestWindow>().OrderBy(row => row.Id).ToArrayAsync(Token);
        windows[0].Attempts = Requests - 1;
        windows[CompletionIndex].Attempts = Completions - 1;
        windows[0].StartedAt = windows[CompletionIndex].StartedAt = clock.Now.ToUnixTimeSeconds();
        await db.SaveChangesAsync(Token);
        await RequestAsync(first, RecoveryMailbox.Address);
        await RequestAsync(second, Another);
        Assert.Equal(1, await db.Set<RegistrationRequest>().CountAsync(Token));
        var code = await ReceiveAsync(issuer, clock);
        await RequireDisabledAsync(issuer, provider, code);
        Assert.False(await SubmitAsync(first, await CompletionAsync(first, Taken)));
        var fields = await CompletionAsync(second, code);
        Assert.False(await SubmitAsync(second, fields));
        clock.Now += TimeSpan.FromMinutes(1);
        Assert.True(await SubmitAsync(second, fields));
        await RequireAccountAsync(issuer);
    }

    /// <summary>Uses the same account store and issuer credentials with public registration switched off.</summary>
    private static async Task RequireDisabledAsync(BrowserHttpsFixture issuer, string provider, string code)
    {
        using var endpoint = new BrowserHttpsEndpoint();
        await using var disabled = await BrowserIssuerHost.CreateHttpsAsync(issuer.Issuer.Account.Journey, provider,
            issuer.Profile.Registration, issuer.Profile.ClientUri, endpoint, recovery: true);
        using var browser = new OrdinarySessionBrowser(endpoint.Address, issuer.Profile.Issuer);
        var fields = await browser.FormAsync(OrdinarySessionBrowser.Login);
        fields[Email] = RecoveryMailbox.Address;
        using var start = await browser.PostAsync(Start, fields);
        Assert.Equal(HttpStatusCode.NotFound, start.StatusCode);
        fields.Remove(Email);
        fields[Code] = code;
        fields[Name] = Owner;
        fields[Secret] = Password;
        using var finish = await browser.PostAsync(Finish, fields);
        Assert.Equal(HttpStatusCode.NotFound, finish.StatusCode);
    }

    /// <summary>Generates a dedicated per-test key shared by the mail worker and enabled issuer replicas.</summary>
    internal static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));

    /// <summary>Requires the original relay envelope and code and verifies a failed transport leaves the same generation available.</summary>
    internal static async Task<string> ReceiveAsync(BrowserHttpsFixture issuer, TimeProvider clock, bool interrupt = false, string address = RecoveryMailbox.Address)
    {
        using var mailbox = new RecoveryMailbox();
        var services = issuer.IssuerServices;
        var protection = services.GetRequiredService<RegistrationProtection>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        if (interrupt)
        {
            var stopped = mailbox.Start(issuer.Profile.Issuer);
            mailbox.Stop();
            using var prior = new RegistrationMailWorker(services.GetRequiredService<IServiceScopeFactory>(), stopped, protection,
                clock, NullLogger<RegistrationMailWorker>.Instance);
            await Assert.ThrowsAnyAsync<System.Net.Mail.SmtpException>(() => prior.DispatchAsync(deadline.Token));
            Assert.False(await prior.DispatchAsync(deadline.Token));
            Assert.IsType<FactorClock>(clock).Now += TimeSpan.FromSeconds(LeaseSeconds);
        }
        var relay = mailbox.Start(issuer.Profile.Issuer);
        using var worker = new RegistrationMailWorker(services.GetRequiredService<IServiceScopeFactory>(), relay, protection,
            clock, NullLogger<RegistrationMailWorker>.Instance);
        var receive = mailbox.ReceiveAsync(deadline.Token, new Uri(issuer.Profile.Issuer, Finish), address);
        Assert.True(await worker.DispatchAsync(deadline.Token));
        Assert.False(await worker.DispatchAsync(deadline.Token));
        return await receive;
    }

    /// <summary>Confirms forged requests and failed audit writes cannot enqueue messages.</summary>
    private static async Task RequireRequestAsync(BrowserHttpsFixture issuer, OrdinarySessionBrowser browser, AccountEditorAuditFault fault)
    {
        var form = new Dictionary<string, string> { [Email] = RecoveryMailbox.Address };
        using var forged = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var user = await db.Users.SingleAsync(row => row.UserName == Taken, Token);
        Assert.True((await manager.SetEmailAsync(user, Another)).Succeeded);
        fault.ArmedEvent = Requested;
        await RequestAsync(browser, Another);
        await RequestAsync(browser, RecoveryMailbox.Address);
        fault.ArmedEvent = null;
        Assert.Equal(1, fault.Fired);
        Assert.False(await db.Set<RegistrationRequest>().AnyAsync(Token));
        Assert.False(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.Event == Requested, Token));
        await RequestAsync(browser, RecoveryMailbox.Address);
    }

    /// <summary>Requires identical public guidance on first request, coalescing and occupied address suppression.</summary>
    internal static async Task RequestAsync(OrdinarySessionBrowser browser, string address)
    {
        var form = await browser.FormAsync(Start);
        form[Email] = address;
        using var response = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, Check));
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(response, address));
    }

    /// <summary>Builds an independent completion form with the maximum accepted password length.</summary>
    internal static async Task<Dictionary<string, string>> CompletionAsync(OrdinarySessionBrowser browser, string code)
    {
        var form = await browser.FormAsync(Finish);
        form[Code] = code;
        form[Name] = Owner;
        form[Secret] = Password.PadRight(MaximumLength, 'x');
        return form;
    }

    /// <summary>Rejects cross-site, overposted and invalid credentials while leaving the original code redeemable.</summary>
    private static async Task RequireRejectionsAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields, AccountEditorAuditFault fault)
    {
        var forged = new Dictionary<string, string>(fields);
        forged.Remove(OrdinarySessionBrowser.Proof);
        using var denied = await browser.PostAsync(Finish, forged);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        var original = fields[Code];
        fields[Code] = original[..^1] + (original[^1] == 'A' ? 'B' : 'A');
        Assert.False(await SubmitAsync(browser, fields));
        fields[Name] = Taken;
        Assert.False(await SubmitAsync(browser, fields));
        fields[Name] = Owner;
        fields[Code] = original;
        fields[Role] = Taken;
        Assert.False(await SubmitAsync(browser, fields));
        fields.Remove(Role);
        fields[Name] = Taken;
        await RequireCorrectionAsync(browser, fields);
        fields[Name] = Owner;
        var password = fields[Secret];
        fields[Secret] = password + 'x';
        await RequireCorrectionAsync(browser, fields);
        fields[Secret] = Taken;
        await RequireCorrectionAsync(browser, fields);
        fields[Secret] = password;
        fault.ArmedEvent = Completed;
        using var failed = await browser.PostAsync(Finish, fields);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        fault.ArmedEvent = null;
    }

    /// <summary>Ensures validation feedback after mailbox proof does not echo the secret.</summary>
    private static async Task RequireCorrectionAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields)
    {
        using var response = await browser.PostAsync(Finish, fields);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, Credentials));
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(response, fields[Code]));
    }

    /// <summary>Returns only the terminal outcome, excluding credentials and form content from diagnostics.</summary>
    private static async Task<bool> SubmitAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields)
    {
        using var response = await browser.PostAsync(Finish, fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var success = await OrdinarySessionBrowser.ContainsAsync(response, Created);
        Assert.Equal(!success, await OrdinarySessionBrowser.ContainsAsync(response, Invalid));
        return success;
    }

    /// <summary>Independently observes the created subject, consumed queue and exactly one pair of audit records.</summary>
    private static async Task RequireAccountAsync(BrowserHttpsFixture issuer, string expected = Owner)
    {
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<RegistrationRequest>().AnyAsync(Token));
        var user = await db.Users.SingleAsync(row => row.Email == RecoveryMailbox.Address, Token);
        Assert.True(user.IsEnabled && user.EmailConfirmed && user.LockoutEnabled && !user.TwoFactorEnabled && user.UserName == expected);
        Assert.False(await db.UserRoles.AnyAsync(row => row.UserId == user.Id, Token));
        Assert.False(await db.UserClaims.AnyAsync(row => row.UserId == user.Id, Token));
        var audits = db.Set<SecurityAuditIntent>().AsNoTracking();
        var started = await audits.SingleAsync(row => row.Event == Requested, Token);
        var completed = await audits.SingleAsync(row => row.Event == Completed, Token);
        Assert.Equal(user.Id, completed.TargetId);
        Assert.Equal(started.CorrelationId, completed.CorrelationId);
    }
}
