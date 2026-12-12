using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises ordinary signed-in browser authority against two real HTTPS issuers sharing native provider state.</summary>
[Collection("administrator-bootstrap")]
public sealed class OrdinarySessionHttpTests(BootstrapFixture fixture)
{
    private const string Owner = "ordinary-session-owner";
    private const string Password = "Synthetic-ordinary-owner-credential-01!";
    private const string UnknownOne = "ordinary-unknown-one", UnknownTwo = "ordinary-unknown-two";
    private const string SignedOut = "You’re signed out", MissingSignOut = "Expected completed sign-out.";
    private const int Attempts = 3;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    /// <summary>Verifies session replacement, exact expiry, audited rollback and single-browser sign-out through actual Razor forms.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_IndependentOrdinarySessions_When_ReplacedExpiredOrSignedOut_Then_BothIssuersEnforceTheSelectedHandle(string provider)
    {
        var clock = Clock();
        var fault = new AccountEditorAuditFault();
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: clock,
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var endpoint = new BrowserHttpsEndpoint();
        await using var replica = await PeerAsync(issuer, endpoint, provider);
        var origin = issuer.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(endpoint.Address, origin);
        var id = await OrdinarySessionEvidence.SeedAsync(issuer, Owner, Password);
        await first.RequireAnonymousAsync();
        await first.RequireSignInProofAsync(Owner, Password);
        await first.SignInAsync(Owner, Password);
        await second.SignInAsync(Owner, Password);
        await first.RequireHomeAsync(Owner);
        using var ordinary = first.Snapshot(origin);
        await ordinary.RequireIsolatedAccountAsync(Owner, Password);
        await ordinary.RequireSeparateAdministratorAsync(issuer);
        await RequireReplacementAsync(first, endpoint.Address);
        await OrdinarySessionEvidence.RequireRollbackAsync(issuer, first, fault, id);
        await RequireLogoutAsync(first, endpoint.Address);
        await OrdinarySessionEvidence.RequireClosedAsync(issuer, id);
        await second.RequireHomeAsync(Owner);
        using var saved = second.Snapshot(origin);
        clock.Now += Lifetime - TimeSpan.FromSeconds(1);
        await second.RequireHomeAsync(Owner);
        clock.Now += TimeSpan.FromSeconds(1);
        await saved.RequireUnavailableAsync();
        await second.RequireUnavailableAsync();
    }

    /// <summary>Proves the durable sign-in window spans issuer instances and usernames, then rechecks a live subject under changing eligibility.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_TwoIssuerRoots_When_AttemptsAndEligibilityChange_Then_SharedLimitsAndCurrentSubjectDecideAdmission(string provider)
    {
        var clock = Clock();
        await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: clock, configureIssuer: Limit);
        using var endpoint = new BrowserHttpsEndpoint();
        await using var replica = await PeerAsync(issuer, endpoint, provider, Limit);
        var origin = issuer.Profile.Issuer;
        using var first = new OrdinarySessionBrowser(origin, origin);
        using var second = new OrdinarySessionBrowser(endpoint.Address, origin);
        var id = await OrdinarySessionEvidence.SeedAsync(issuer, Owner, Password, RecoveryMailbox.Address);
        const string wrong = "incorrect-ordinary-proof";
        await first.SignInAsync(Owner, wrong, accepted: false);
        await second.SignInAsync(UnknownOne, wrong, accepted: false);
        await first.SignInAsync(UnknownTwo, wrong, accepted: false);
        await second.SignInAsync(Owner, Password, accepted: false);
        await RecoveryPasswordEvidence.RequireSharedLimitAsync(issuer, first, second, clock, id, Owner, Password);
        await OrdinarySessionEvidence.RequireFailuresAsync(issuer, id, 0);
        clock.Now += TimeSpan.FromMinutes(1);
        await first.SignInAsync(Owner, wrong, accepted: false);
        await OrdinarySessionEvidence.RequireFailuresAsync(issuer, id, 1);
        await second.SignInAsync(Owner, Password);
        await RecoveryPasswordEvidence.RequireSessionSurvivesAsync(first, second, Owner, Password);
        await OrdinarySessionEvidence.RequireFailuresAsync(issuer, id, 0);
        await OrdinarySessionEvidence.RequireEligibilityAsync(issuer, second, origin, endpoint.Address, id, Owner);
    }

    /// <summary>Checks that a form bound to the replaced session cannot affect its successor or restore the previous handle.</summary>
    private static async Task RequireReplacementAsync(OrdinarySessionBrowser first, Uri endpoint)
    {
        var stale = await first.FormAsync(OrdinarySessionBrowser.Logout);
        using var original = first.Snapshot(endpoint);
        await first.SignInAsync(Owner, Password);
        using var rejected = await first.PostAsync(OrdinarySessionBrowser.Logout, stale);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await first.RequireHomeAsync(Owner);
        await original.RequireUnavailableAsync();
    }

    /// <summary>Shows confirming GET permits cancellation, missing proof has no effect and a saved copy cannot outlive the confirmed POST.</summary>
    private static async Task RequireLogoutAsync(OrdinarySessionBrowser browser, Uri endpoint)
    {
        var form = await browser.FormAsync(OrdinarySessionBrowser.Logout);
        await browser.RequireHomeAsync(Owner);
        using var saved = browser.Snapshot(endpoint);
        var missing = new Dictionary<string, string>(form);
        missing.Remove(OrdinarySessionBrowser.Proof);
        using var rejected = await browser.PostAsync(OrdinarySessionBrowser.Logout, missing);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await browser.RequireHomeAsync(Owner);
        using var completed = await browser.PostAsync(OrdinarySessionBrowser.Logout, form);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(completed, SignedOut), MissingSignOut);
        await saved.RequireUnavailableAsync();
    }

    /// <summary>Shares crypto, provider and the public authority while retaining a separate socket and independent service root.</summary>
    private static Task<BrowserIssuerHost> PeerAsync(BrowserHttpsFixture issuer, BrowserHttpsEndpoint endpoint, string provider,
        Action<IServiceCollection>? configure = null) => BrowserIssuerHost.CreateHttpsAsync(issuer.Issuer.Account.Journey, provider,
            issuer.Profile.Registration, issuer.Profile.ClientUri, endpoint, configure: configure, recovery: true);

    /// <summary>Counts attempts in the production shared window using a small configured bound.</summary>
    private static void Limit(IServiceCollection services) => services.PostConfigure<OrdinarySessionPolicy>(policy => policy.AttemptsPerMinute = Attempts);

    /// <summary>Preserves the independent production authenticator's current time and makes the ordinary deadline exactly reproducible.</summary>
    private static FactorClock Clock() => new(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
}
