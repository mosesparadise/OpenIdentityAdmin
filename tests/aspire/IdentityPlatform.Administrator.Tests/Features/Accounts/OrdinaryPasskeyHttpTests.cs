using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AuthenticatorEvidence;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.PasskeyJourney;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises the native Identity passkey handler and the audited ordinary issuer boundary on both providers.</summary>
[Collection("administrator-bootstrap")]
public sealed class OrdinaryPasskeyHttpTests(BootstrapFixture fixture)
{
    private const string Replaced = "OrdinaryPasskeyReplaced", Removed = "OrdinaryPasskeyRemoved";

    /// <summary>Checks exact origin, RP, device verification, replay, expiry and concurrency for a real zero-counter signature.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ARegisteredPasskey_When_TwoReplicasReceiveTheAssertion_Then_OnlyOneSessionStarts(string provider)
    {
        var clock = new FactorClock(DateTimeOffset.UtcNow);
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: clock);
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(host.Issuer.Account.Journey, provider,
            host.Profile.Registration, host.Profile.ClientUri, endpoint, recovery: true);
        using var journey = new PasskeyJourney(host);
        using var key = new PasskeyDevice(host.Profile.Issuer);
        await journey.PrepareAsync();
        await RequireVerifiedEnrollmentAsync(host, journey, key, clock);
        clock.Now = clock.Now.AddSeconds(1);
        await RejectAsync(journey, key, clock);
        var fields = await journey.AssertionAsync(html => key.AssertCredential(html));
        using var other = journey.Copy(endpoint.Address);
        using var replay = journey.Copy(host.Profile.Issuer);
        var results = await Task.WhenAll(SubmitAsync(journey.Browser, fields), SubmitAsync(other, fields));
        Assert.Single(results, value => value);
        Assert.False(await SubmitAsync(replay, fields));
        await replay.RequireAnonymousAsync();
        const int Starts = 3;
        await OrdinarySessionCandidates.RequireCountsAsync(host, journey.Subject, Starts, Starts);
        clock.Now = clock.Now.AddSeconds(1);
        await journey.LoginAsync(key);
        await RequireLockedAsync(host, journey, key, clock);
    }

    /// <summary>Requires verified device presence and rejects stale creation state without persisting any native passkey.</summary>
    private static async Task RequireVerifiedEnrollmentAsync(BrowserHttpsFixture host, PasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        const int ExpiryMinutes = 5;
        var unverified = await journey.FormAsync(key, verified: false);
        await journey.SaveAsync(unverified, false);
        var form = await journey.FormAsync(key);
        clock.Now = clock.Now.AddMinutes(ExpiryMinutes);
        await journey.SaveAsync(form, false);
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<IdentityUserPasskey<string>>().AnyAsync(row => row.UserId == journey.Subject, Token));
        var html = await journey.Browser.SetupAsync(Settings);
        form[Ticket] = IdentityPlatform.Issuer.Tests.Fixtures.IssuerEnvironment.InputValue(html, Ticket);
        form[Device] = key.Register(html);
        await journey.SaveAsync(form);
    }

    /// <summary>Checks current lockout after a genuine challenge was delivered to a previously eligible owner.</summary>
    private static async Task RequireLockedAsync(BrowserHttpsFixture host, PasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        clock.Now = clock.Now.AddSeconds(1);
        var signed = await journey.AssertionAsync(html => key.AssertCredential(html));
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var until = clock.Now.AddMinutes(1);
        Assert.Equal(1, await db.Users.Where(row => row.Id == journey.Subject)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, until), Token));
        Assert.False(await SubmitAsync(journey.Browser, signed));
        await journey.Browser.RequireUnavailableAsync();
    }

    /// <summary>Rejects signed responses that violate any one of the relying-party requirements.</summary>
    private static async Task RejectAsync(PasskeyJourney journey, PasskeyDevice key, FactorClock clock)
    {
        const int ExpiryMinutes = 5;
        const string WrongHost = "other.invalid", WrongOrigin = "https://localhost:1";
        foreach (var sign in new Func<string, string>[]
        {
            html => key.AssertCredential(html, verified: false),
            html => key.AssertCredential(html, host: WrongHost),
            html => key.AssertCredential(html, origin: WrongOrigin),
            html => key.AssertCredential(html, embedded: true)
        })
        {
            Assert.False(await SubmitAsync(journey.Browser, await journey.AssertionAsync(sign)));
        }
        var expired = await journey.AssertionAsync(html => key.AssertCredential(html));
        clock.Now = clock.Now.AddMinutes(ExpiryMinutes);
        Assert.False(await SubmitAsync(journey.Browser, expired));
        var old = await journey.AssertionAsync(html => key.AssertCredential(html));
        _ = await journey.Browser.SetupAsync(Login);
        Assert.False(await SubmitAsync(journey.Browser, old));
        await journey.Browser.RequireAnonymousAsync();
    }
    /// <summary>Proves fresh app proof, antiforgery, exact readback, audit rollback and old-credential rejection during replacement.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AWorkingPasskey_When_ReplacementIsInterrupted_Then_TheOriginalSurvivesUntilACompleteChange(string provider)
    {
        var fault = new AccountEditorAuditFault();
        var corrupt = new KeyMutation();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System),
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault, corrupt)));
        using var journey = new PasskeyJourney(host);
        using var first = new PasskeyDevice(host.Profile.Issuer);
        using var next = new PasskeyDevice(host.Profile.Issuer);
        await journey.PrepareAsync();
        var enrollment = await journey.FormAsync(first);
        await RejectChangesAsync(journey, enrollment);
        using var prior = journey.Browser.Snapshot(host.Profile.Issuer);
        await journey.SaveAsync(enrollment);
        await prior.RequireUnavailableAsync();
        await journey.LoginAsync(first);
        var replacement = await journey.FormAsync(next);
        corrupt.Armed = true;
        using var broken = await journey.Browser.PostAsync(Settings, replacement);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, broken.StatusCode);
        Assert.True(corrupt.Fired);
        fault.ArmedEvent = Replaced;
        using var lost = await journey.Browser.PostAsync(Settings, replacement);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, lost.StatusCode);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        using var independent = new PasskeyJourney(host);
        await independent.LoginAsync(first);
        await journey.SaveAsync(replacement);
        await independent.Browser.RequireUnavailableAsync();
        await journey.LoginAsync(first, accepted: false);
        await journey.LoginAsync(next);
        await OrdinaryAuthenticatorHttpTests.RequireAuditAsync(host, journey.Subject, Replaced);
    }

    /// <summary>Checks the form cannot be submitted without antiforgery or with wrong password or app proof.</summary>
    private static async Task RejectChangesAsync(PasskeyJourney journey, Dictionary<string, string> form)
    {
        var forged = new Dictionary<string, string>(form);
        forged.Remove(OrdinarySessionBrowser.Proof);
        using var rejected = await journey.Browser.PostAsync(Settings, forged);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await journey.SaveAsync(new(form)
        {
            [Password] = Owner
        }, false);
        await journey.SaveAsync(new(form)
        {
            [Code] = FactorOracle.InvalidCode(journey.Seed)
        }, false);
    }

    /// <summary>Checks that removal retires the device and unused assertions while retaining a separate app-based fallback.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnEnrolledPasskey_When_TheOwnerRemovesIt_Then_SessionsAndTheNativeCredentialAreRevoked(string provider)
    {
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System));
        using var journey = new PasskeyJourney(host);
        using var key = new PasskeyDevice(host.Profile.Issuer);
        await journey.PrepareAsync();
        await journey.SaveAsync(await journey.FormAsync(key));
        await journey.LoginAsync(key);
        var pending = await journey.AssertionAsync(html => key.AssertCredential(html));
        using var captured = journey.Copy(host.Profile.Issuer);
        var form = await journey.FormAsync(null);
        using var before = journey.Browser.Snapshot(host.Profile.Issuer);
        await journey.SaveAsync(form);
        await before.RequireUnavailableAsync();
        Assert.False(await SubmitAsync(captured, pending));
        await journey.LoginAsync(key, accepted: false);
        _ = await BeginAsync(journey.Browser);
        await OrdinaryAuthenticatorHttpTests.RequireAuditAsync(host, journey.Subject, Removed);
    }

    /// <summary>Requires the new app and the reset password while retaining the current passkey and rejecting all older challenges.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_PendingAssertions_When_TheAppOrPasswordChanges_Then_OnlyNewChallengesCanSignIn(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System));
        var host = test.Environment;
        using var journey = new PasskeyJourney(host);
        using var key = new PasskeyDevice(host.Profile.Issuer);
        await journey.PrepareAsync();
        await journey.SaveAsync(await journey.FormAsync(key));
        await journey.LoginAsync(key);
        var old = await journey.AssertionAsync(html => key.AssertCredential(html));
        var (next, change) = await SetupAsync(journey.Browser, Manage);
        change[Proof] = await journey.NextAsync();
        await ChangeAsync(journey.Browser, Manage, change);
        Assert.False(await SubmitAsync(journey.Browser, old));
        await journey.LoginAsync(key);
        old = await journey.AssertionAsync(html => key.AssertCredential(html));
        await OrdinaryAuthenticatorHttpTests.RequireResetAsync(test, journey.Browser, journey.Subject, next, change[Code]);
        Assert.False(await SubmitAsync(journey.Browser, old));
        await journey.LoginAsync(key);
    }

    /// <summary>Simulates a save callback substituting a different key under the accepted credential ID.</summary>
    private sealed class KeyMutation : SaveChangesInterceptor
    {
        internal bool Armed
        {
            get; set;
        }
        internal bool Fired
        {
            get; private set;
        }

        /// <summary>Changes one stored key byte only during the armed native insertion.</summary>
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<IdentityUserPasskey<string>>()
                .SingleOrDefault(entry => entry.State == EntityState.Added) is { } added)
            {
                added.Entity.Data.PublicKey[0] ^= byte.MaxValue;
                Armed = false;
                Fired = true;
            }
            return ValueTask.FromResult(result);
        }
    }
}
