using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Features.ProtocolAdmission;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Runs administrator initiation, actual SMTP delivery and concurrent owner redemption against each native database.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountRecoveryHttpTests(BootstrapFixture fixture)
{
    private const string Suffix = "/recovery-requests", Separator = "/", Confirm = """{"confirmed":true}""";
    private const string Reset = "/account/recovery/reset", Code = "code", Password = "password", Csrf = "__RequestVerificationToken";
    private const string Success = "Your password was changed.", Event = "UserPasswordRecovered";
    private const string PilotName = "synthetic-browser-pilot", WrongEmail = "other-owner@example.test", WrongPassword = "wrong-test-credential";
    private const string RecoveryGrant = "users.recovery";
    private const string NewPassword = "another-synthetic-recovery-password";

    /// <summary>Requires a real password change and one audit, while a repeated private code and the original password both fail.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AConfirmedOrdinaryUser_When_TheOwnerCompletesRecovery_Then_OnePasswordChangeCommits(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        var fault = new AccountEditorAuditFault();
        var publication = new DeletionResponseWitness();
        await using var pilot = await BrowserPilotClient.CreateAsync();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, pilot: pilot, recovery: true, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault, publication)),
            configureIssuer: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var mailbox = new RecoveryMailbox();
        var relay = mailbox.Start(test.Environment.Profile.Issuer);
        var id = await SeedAddressAsync(test, token);
        await RecoveryOwnerBrowser.RequireIndependentAsync(test, token);
        await ConfirmAddressAsync(test, mailbox, relay, id, token);
        using var firstBrowser = IssuerEnvironment.CreateBrowserClient();
        var existing = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, firstBrowser);
        var access = await DisablementEvidence.SeedAsync(test, id);
        await InitiateAsync(test, id, fault, token);
        await access.RequireAccessAsync(test, id, existing.ExpectedSessionId!, revoked: false);
        var code = await ReceiveAfterInterruptionAsync(test, mailbox, relay, id, token);
        fault.ArmedEvent = Event;
        Assert.False(await SubmitAsync(test, code, token, HttpStatusCode.ServiceUnavailable));
        Assert.Equal(2, fault.Fired);
        await access.RequireAccessAsync(test, id, existing.ExpectedSessionId!, revoked: false);
        fault.ArmedEvent = null;
        var outcomes = await Task.WhenAll(SubmitAsync(test, code, token), SubmitAsync(test, code, token));
        Assert.Single(outcomes, result => result);
        await access.RequireAccessAsync(test, id, existing.ExpectedSessionId!, revoked: true);
        await RequireAuditsAsync(test, id, token);
        await RequireFreshSignInAsync(test, pilot, existing, token);
        mailbox.Stop();
        await RecoveryDispatchEvidence.RequireSuppressedAsync(test, relay, id, token);
        var restarted = mailbox.Start(test.Environment.Profile.Issuer);
        var replacement = await DeletionLifecycle.RequireAsync(test, id, fault, () => ReceiveAsync(test, mailbox, restarted, token),
            credential => SubmitAsync(test, credential, token));
        await publication.RequireAsync(test, replacement);
    }

    /// <summary>Verifies the previous code and password are unusable and a new sign-in succeeds with the recovered credential.</summary>
    private static async Task RequireFreshSignInAsync(ApplicationHttpFixture test, BrowserPilotClient pilot, TestFlow existing, CancellationToken token)
    {
        using var rejected = await pilot.Client.ExchangeAsync(existing.Code, existing.Verifier, cancellationToken: token);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client);
        Assert.False(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, test.Environment.Issuer.Account.Password));
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, NewPassword));
        using var fresh = IssuerEnvironment.CreateBrowserClient();
        var login = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, fresh, NewPassword);
        using var accepted = await pilot.Client.ExchangeAsync(login.Code, login.Verifier, cancellationToken: token);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    /// <summary>Requires the correct password, exact profile email and separate single-use mailbox proof before administrator initiation.</summary>
    private static async Task ConfirmAddressAsync(ApplicationHttpFixture test, RecoveryMailbox mailbox, RecoveryMail relay, string id, CancellationToken token)
    {
        var password = test.Environment.Issuer.Account.Password;
        Assert.False(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, WrongPassword, RecoveryMailbox.Address));
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, password, WrongEmail));
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, token));
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, password, RecoveryMailbox.Address));
        Assert.False(await db.Users.Where(row => row.Id == id).Select(row => row.EmailConfirmed).SingleAsync(token));
        var code = await ReceiveAsync(test, mailbox, relay, token);
        Assert.False(await SubmitAsync(test, code, token));
        code = await RequireFreshConfirmationAsync(test, mailbox, relay, id, code, token);
        Assert.True(await RecoveryOwnerBrowser.ConfirmAsync(test, code));
        Assert.False(await RecoveryOwnerBrowser.ConfirmAsync(test, code));
        Assert.True(await db.Users.Where(row => row.Id == id).Select(row => row.EmailConfirmed).SingleAsync(token));
    }

    /// <summary>Prevents an expired challenge or a code delivered for a replaced profile from confirming the address.</summary>
    private static async Task<string> RequireFreshConfirmationAsync(ApplicationHttpFixture test, RecoveryMailbox mailbox, RecoveryMail relay,
        string id, string original, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        user.Email = WrongEmail;
        user.NormalizedEmail = WrongEmail.ToUpperInvariant();
        user.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(token);
        Assert.False(await RecoveryOwnerBrowser.ConfirmAsync(test, original));
        user.Email = RecoveryMailbox.Address;
        user.NormalizedEmail = RecoveryMailbox.Address.ToUpperInvariant();
        user.SecurityStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(token);
        Assert.False(await RecoveryOwnerBrowser.ConfirmAsync(test, original));
        var password = test.Environment.Issuer.Account.Password;
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, password, RecoveryMailbox.Address));
        var expired = await ReceiveAsync(test, mailbox, relay, token);
        var now = test.Now.ToUnixTimeSeconds();
        await db.Set<RecoveryRequest>().Where(row => row.UserId == id).ExecuteUpdateAsync(update => update.SetProperty(row => row.ExpiresAt, now), token);
        Assert.False(await RecoveryOwnerBrowser.ConfirmAsync(test, expired));
        Assert.True(await RecoveryOwnerBrowser.CheckAsync(test, PilotName, password, RecoveryMailbox.Address));
        return await ReceiveAsync(test, mailbox, relay, token);
    }

    /// <summary>Exercises failed audit rollback, a browser-authorized request and a duplicate acknowledgement through the direct API.</summary>
    private static async Task InitiateAsync(ApplicationHttpFixture test, string id, AccountEditorAuditFault fault, CancellationToken token)
    {
        const string Requested = "UserRecoveryRequested";
        await RequireSingleGrantAsync(test, token);
        var path = UserDirectoryData.ApiCollection + Separator + id + Suffix;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        var version = review.Headers.ETag!.ToString();
        fault.ArmedEvent = Requested;
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, path, Confirm, version), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.True(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id && row.ConfirmAddress && row.Consumed, token));
        fault.ArmedEvent = null;
        var browser = UserDirectoryData.BrowserCollection + Separator + id + Suffix;
        var proof = await AccountEditorWire.ProofAsync(test, Suffix);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, browser, Confirm, version, direct: false), HttpStatusCode.BadRequest);
        using var receipt = await test.CatalogueAsync(HttpMethod.Post, browser, Confirm, version, direct: false, csrf: proof);
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        using var duplicate = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, version);
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        Assert.Equal(review.Headers.ETag, duplicate.Headers.ETag);
        await GrantState.AddClaimAsync(test.Environment.Issuer.Account, GrantCases.Identity, GrantCases.ClaimType, GrantCases.UserRead);
        await GrantState.RemoveClaimAsync(test.Environment.Issuer.Account, GrantCases.Identity, RecoveryGrant);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, path, Confirm, version), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(test.CatalogueAsync(HttpMethod.Post, browser, Confirm, version, direct: false, csrf: proof), HttpStatusCode.Forbidden);
    }

    /// <summary>Restricts the actor to the one native recovery grant before either management transport reviews or initiates a request.</summary>
    private static async Task RequireSingleGrantAsync(ApplicationHttpFixture test, CancellationToken token)
    {
        var actor = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(actor, GrantCases.Identity);
        var role = await GrantState.RoleIdAsync(actor, GrantCases.Identity);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await db.RoleClaims.Where(row => row.RoleId == role && row.ClaimType == GrantCases.ClaimType && row.ClaimValue != RecoveryGrant)
            .ExecuteDeleteAsync(token);
        GrantState.RequirePermissions([RecoveryGrant], await actor.ReadAsync());
    }

    /// <summary>Stops the relay after queue admission and restarts the worker at the acknowledged lease deadline.</summary>
    private static async Task<string> ReceiveAfterInterruptionAsync(ApplicationHttpFixture test, RecoveryMailbox mailbox, RecoveryMail relay, string id, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var initial = await db.Set<RecoveryRequest>().AsNoTracking().SingleAsync(row => row.UserId == id, token);
        mailbox.Stop();
        await RecoveryDispatchEvidence.DrainAsync(test, relay, TimeProvider.System, token);
        var claimed = await db.Set<RecoveryRequest>().AsNoTracking().SingleAsync(row => row.UserId == id, token);
        Assert.False(claimed.Delivered || claimed.Consumed);
        Assert.Equal((initial.Id, initial.ExpiresAt, 1), (claimed.Id, claimed.ExpiresAt, claimed.Attempts));
        Assert.False(string.IsNullOrEmpty(claimed.Verifier));
        var restarted = mailbox.Start(test.Environment.Profile.Issuer);
        var clock = new FactorClock(DateTimeOffset.FromUnixTimeSeconds(claimed.NextAttemptAt));
        var code = await ReceiveAsync(test, mailbox, restarted, token, clock);
        var delivered = await db.Set<RecoveryRequest>().AsNoTracking().SingleAsync(row => row.UserId == id, token);
        Assert.True(delivered.Delivered && !delivered.Consumed);
        Assert.True(claimed.Verifier == delivered.Verifier);
        Assert.Equal(initial.ExpiresAt, delivered.ExpiresAt);
        return code;
    }

    /// <summary>Receives a code from an isolated mailbox using the actual worker transport.</summary>
    private static async Task<string> ReceiveAsync(ApplicationHttpFixture test, RecoveryMailbox mailbox, RecoveryMail relay, CancellationToken token, TimeProvider? clock = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        const int DeliverySeconds = 20;
        deadline.CancelAfter(TimeSpan.FromSeconds(DeliverySeconds));
        var pending = mailbox.ReceiveAsync(deadline.Token);
        await RecoveryDispatchEvidence.DrainAsync(test, relay, clock ?? TimeProvider.System, deadline.Token);
        return await pending;
    }

    /// <summary>Distinguishes the initiating administrator from the account holder who changed the password.</summary>
    private static async Task RequireAuditsAsync(ApplicationHttpFixture test, string id, CancellationToken token)
    {
        const string Requested = "UserRecoveryRequested";
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var audits = await db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.TargetId == id &&
            (row.Event == Event || row.Event == Requested)).ToArrayAsync(token);
        Assert.Equal(test.Environment.Issuer.Account.ActorId, Assert.Single(audits, row => row.Event == Requested).ActorId);
        Assert.Equal(id, Assert.Single(audits, row => row.Event == Event).ActorId);
    }

    /// <summary>Prepares an unconfirmed profile destination on the synthetic password-bearing pilot.</summary>
    private static async Task<string> SeedAddressAsync(ApplicationHttpFixture test, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = await db.Set<PilotManifest>().Select(row => row.UserId).SingleAsync(token);
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        user.Email = RecoveryMailbox.Address;
        user.NormalizedEmail = RecoveryMailbox.Address.ToUpperInvariant();
        user.EmailConfirmed = false;
        await db.SaveChangesAsync(token);
        return id;
    }

    /// <summary>Submits the issuer's real antiforgery form from an independent owner browser.</summary>
    private static async Task<bool> SubmitAsync(ApplicationHttpFixture test, string code, CancellationToken token, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var browser = IssuerEnvironment.CreateBrowserClient();
        var url = new Uri(test.Environment.Profile.Issuer, Reset);
        using var page = await browser.GetAsync(url, token);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var proof = IssuerEnvironment.InputValue(await page.Content.ReadAsStringAsync(token), Csrf);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { [Code] = code, [Password] = NewPassword, [Csrf] = proof });
        using var response = await browser.PostAsync(url, form, token);
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadAsStringAsync(token)).Contains(Success, StringComparison.Ordinal);
    }
}
