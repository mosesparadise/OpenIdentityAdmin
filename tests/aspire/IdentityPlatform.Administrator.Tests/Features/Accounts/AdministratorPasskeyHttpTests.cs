using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AdministratorPasskeyJourney;
using static IdentityPlatform.Administrator.Tests.Fixtures.AdministratorJourney;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Verifies privileged passkey boundaries over HTTPS with native Identity and actual administrator enrollments.</summary>
[Collection("administrator-bootstrap")]
public sealed class AdministratorPasskeyHttpTests(BootstrapFixture fixture)
{
    private const string FormCookie = "__Host-pilot-antiforgery";
    private const string SignIn = "administrator-passkey-login", Replaced = "administrator-passkey-replaced";
    private const string Accepted = "accepted", Denied = "denied", Method = "passkey";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Checks user verification, exact issuer, expiry, lockout, replay and authority across two issuers.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AZeroCounterDevice_When_AdministratorsSubmitTheSameAssertion_Then_OneVerifiedSessionCommits(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, clock: clock);
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(host.Issuer.Account.Journey, provider,
            host.Profile.Registration, host.Profile.ClientUri, endpoint);
        using var journey = new AdministratorPasskeyJourney(host);
        using var key = new PasskeyDevice(host.Profile.Issuer);
        await journey.Browser.RequireStatusAsync(Manage, HttpStatusCode.Unauthorized);
        await journey.ManualAsync();
        var change = await journey.ChangeAsync(key);
        await journey.SaveAsync(new(change)
        {
            [Password] = Method
        }, HttpStatusCode.BadRequest);
        await journey.SaveAsync(change);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(0, await db.Set<AdministratorAuthentication>().Select(row => row.Failures).SingleAsync(Token));
        clock.Now = clock.Now.AddSeconds(1);
        await RequireDeniedAsync(journey, key, clock);
        await RequireBrowserBindingAsync(journey, key, clock);
        var fields = await journey.AssertionAsync(html => key.AssertCredential(html));
        using var peerBrowser = journey.Browser.CopyCookies(endpoint.Address, ChallengeCookie, FormCookie);
        using var replay = journey.Browser.CopyCookies(host.Profile.Issuer, ChallengeCookie, FormCookie);
        var results = await Task.WhenAll(SubmitAsync(journey.Browser, fields), SubmitAsync(peerBrowser, fields));
        Assert.Single(results, value => value);
        Assert.False(await SubmitAsync(replay, fields));
        await replay.RequireStatusAsync(AdministratorJourney.Security, HttpStatusCode.Unauthorized);
        await RequireLedgerAsync(host, journey, key, clock);
    }

    /// <summary>Uses real signatures with individual proof mismatches and the exact closed expiry boundary.</summary>
    private static async Task RequireDeniedAsync(AdministratorPasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        const string Foreign = "other.invalid", Origin = "https://other.invalid";
        const int Expiry = 5;
        foreach (var sign in new Func<string, string>[] {
            html => key.AssertCredential(html, verified: false), html => key.AssertCredential(html, host: Foreign),
            html => key.AssertCredential(html, origin: Origin), html => key.AssertCredential(html, embedded: true) })
        {
            Assert.False(await SubmitAsync(journey.Browser, await journey.AssertionAsync(sign)));
        }
        var fields = await journey.AssertionAsync(html => key.AssertCredential(html));
        clock.Now = clock.Now.AddMinutes(Expiry);
        Assert.False(await SubmitAsync(journey.Browser, fields));
    }

    /// <summary>Rejects application-intent substitution and preserves the original entry deadline across fresh challenges.</summary>
    private static async Task RequireBrowserBindingAsync(AdministratorPasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        const int NearExpiry = 299;
        const string Query = "?Intent=", Restart = "Return to your application and start again.";
        var first = IssuerContinuationProviderFixture.Selector();
        var second = IssuerContinuationProviderFixture.Selector();
        var browser = journey.Browser;
        await browser.SetupAsync(BrowserIssuerHttp.Login + Query + first);
        await browser.SetupAsync(BrowserIssuerHttp.Login + Query + second);
        clock.Now = clock.Now.AddSeconds(NearExpiry);
        var html = await browser.SetupAsync(Entry + Query + first);
        var fields = new Dictionary<string, string>
        {
            [Antiforgery] = Input(html, Antiforgery),
            [Device] = key.AssertCredential(html)
        };
        Assert.False(await SubmitAsync(browser, fields));
        fields[BrowserIssuerHttp.Intent] = second;
        Assert.False(await SubmitAsync(browser, fields));
        fields[BrowserIssuerHttp.Intent] = first;
        clock.Now = clock.Now.AddSeconds(1);
        using var expired = await browser.PostAsync(Entry, fields);
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(expired, Restart));
        Assert.False(await OrdinarySessionBrowser.ContainsAsync(expired, first));
        await browser.RequireStatusAsync(AdministratorJourney.Security, HttpStatusCode.Unauthorized);
    }

    /// <summary>Verifies the committed method and anonymous denials, then changes native lockout before another signed request.</summary>
    private static async Task RequireLedgerAsync(BrowserHttpsFixture host, AdministratorPasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var session = await db.Set<AdministratorSession>().AsNoTracking().SingleAsync(row => !row.Revoked, Token);
        Assert.Equal(Method, session.AuthenticationMethods);
        Assert.Equal(0, session.PasswordVerifiedAt);
        Assert.Equal(clock.Now.ToUnixTimeSeconds(), session.FactorVerifiedAt);
        Assert.Equal(0, await db.Set<AdministratorAuthentication>().Select(row => row.Failures).SingleAsync(Token));
        var audits = db.Set<SecurityAuditIntent>().Where(row => row.Event == SignIn);
        Assert.Equal(1, await audits.CountAsync(row => row.Outcome == Accepted && row.ActorId == session.UserId, Token));
        Assert.True(await audits.AnyAsync(row => row.Outcome == Denied && row.ActorId == null, Token));
        clock.Now = clock.Now.AddSeconds(1);
        var until = clock.Now.AddMinutes(1);
        Assert.Equal(1, await db.Users.Where(row => row.Id == session.UserId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, until), Token));
        await journey.LoginAsync(key, false);
    }

    /// <summary>Proves the old credential survives an audit failure and the committed successor invalidates prior sessions and keys.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnAdministratorKey_When_ReplacementAuditFails_Then_OnlyACommittedReplacementInvalidatesIt(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System),
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var journey = new AdministratorPasskeyJourney(host);
        using var first = new PasskeyDevice(host.Profile.Issuer);
        using var next = new PasskeyDevice(host.Profile.Issuer);
        await journey.ManualAsync();
        var enrollment = await journey.ChangeAsync(first);
        await journey.SaveAsync(enrollment);
        await journey.LoginAsync(first);
        var change = await journey.ChangeAsync(next);
        await journey.SaveAsync(new(change)
        {
            [CodeField] = enrollment[CodeField]
        }, HttpStatusCode.BadRequest);
        await journey.SaveAsync(new(change)
        {
            [Remove] = Remove
        }, HttpStatusCode.BadRequest);
        fault.ArmedEvent = Replaced;
        await journey.SaveAsync(change, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        using var peer = new AdministratorPasskeyJourney(host);
        await peer.LoginAsync(first);
        var other = await peer.Browser.FormAsync(Manage);
        await peer.SaveAsync(new(change)
        {
            [Antiforgery] = other[Antiforgery]
        }, HttpStatusCode.BadRequest);
        await journey.SaveAsync(change);
        await peer.Browser.RequireStatusAsync(AdministratorJourney.Security, HttpStatusCode.Unauthorized);
        await journey.LoginAsync(first, false);
        await journey.LoginAsync(next);
        await journey.SaveAsync(await journey.ChangeAsync(null));
        await journey.LoginAsync(next, false);
        await RequireEmptyAsync(host);
    }

    /// <summary>Protects the app recovery and code regeneration boundaries against a previously signed device response.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AWaitingAssertion_When_RecoveryCodesOrTheAppChange_Then_StaleProofCannotRestoreAccess(string provider)
    {
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System));
        using var journey = new AdministratorPasskeyJourney(host);
        using var key = new PasskeyDevice(host.Profile.Issuer);
        await journey.ManualAsync();
        await journey.SaveAsync(await journey.ChangeAsync(key, verified: false), HttpStatusCode.BadRequest);
        await journey.SaveAsync(await journey.ChangeAsync(key));
        await journey.LoginAsync(key);
        var pending = await journey.AssertionAsync(html => key.AssertCredential(html));
        using var replay = journey.Browser.CopyCookies(host.Profile.Issuer, ChallengeCookie, FormCookie);
        await journey.RotateAsync(replace: false);
        Assert.False(await SubmitAsync(replay, pending));
        await journey.LoginAsync(key);
        await journey.RotateAsync(replace: true);
        await journey.LoginAsync(key, false);
        await RequireEmptyAsync(host);
    }

    /// <summary>Rechecks that no native key or protected administrator binding remains in a fresh scope.</summary>
    private static async Task RequireEmptyAsync(BrowserHttpsFixture host)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<AdministratorPasskey>().AnyAsync(Token));
        Assert.False(await db.Set<IdentityUserPasskey<string>>().AnyAsync(Token));
    }
}
