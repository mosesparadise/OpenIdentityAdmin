using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ProtocolAdmission;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Runs administrator initiation, actual SMTP delivery and concurrent owner redemption against each native database.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountRecoveryHttpTests(BootstrapFixture fixture)
{
    private const string Suffix = "/recovery-requests", Separator = "/", Confirm = """{"confirmed":true}""";
    private const string Reset = "/account/recovery/reset", Code = "code", Password = "password", Csrf = "__RequestVerificationToken";
    private const string Success = "Your password was changed.", Event = "UserPasswordRecovered";
    private const string NewPassword = "another-synthetic-recovery-password";

    /// <summary>Requires a real password change and one audit, while a repeated private code and the original password both fail.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AConfirmedOrdinaryUser_When_TheOwnerCompletesRecovery_Then_OnePasswordChangeCommits(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        await using var pilot = await BrowserPilotClient.CreateAsync();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, pilot: pilot, recovery: true, clock: new FactorClock(TimeProvider.System));
        using var mailbox = new RecoveryMailbox();
        var relay = mailbox.Start(test.Environment.Profile.Issuer);
        var id = await SeedAddressAsync(test, token);
        using var firstBrowser = IssuerEnvironment.CreateBrowserClient();
        var existing = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, firstBrowser);
        var path = UserDirectoryData.ApiCollection + Separator + id + Suffix;
        using var review = await test.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        using var receipt = await test.CatalogueAsync(HttpMethod.Post, path, Confirm, review.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        const int DeliverySeconds = 20;
        deadline.CancelAfter(TimeSpan.FromSeconds(DeliverySeconds));
        var pending = mailbox.ReceiveAsync(deadline.Token);
        using var worker = new RecoveryMailWorker(test.Environment.IssuerServices.GetRequiredService<IServiceScopeFactory>(), relay,
            TimeProvider.System, NullLogger<RecoveryMailWorker>.Instance);
        Assert.True(await worker.DispatchAsync(deadline.Token));
        var code = await pending;
        var outcomes = await Task.WhenAll(SubmitAsync(test, code, token), SubmitAsync(test, code, token));
        Assert.Single(outcomes, result => result);
        await RequireAuditsAsync(test, id, token);
        using var rejected = await pilot.Client.ExchangeAsync(existing.Code, existing.Verifier, cancellationToken: token);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client);
        using var fresh = IssuerEnvironment.CreateBrowserClient();
        var login = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, fresh, NewPassword);
        using var accepted = await pilot.Client.ExchangeAsync(login.Code, login.Verifier, cancellationToken: token);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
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

    /// <summary>Prepares a pre-existing verified destination on the synthetic password-bearing pilot.</summary>
    private static async Task<string> SeedAddressAsync(ApplicationHttpFixture test, CancellationToken token)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = await db.Set<PilotManifest>().Select(row => row.UserId).SingleAsync(token);
        var user = await db.Users.SingleAsync(row => row.Id == id, token);
        user.Email = RecoveryMailbox.Address;
        user.NormalizedEmail = RecoveryMailbox.Address.ToUpperInvariant();
        user.EmailConfirmed = true;
        await db.SaveChangesAsync(token);
        return id;
    }

    /// <summary>Submits the issuer's real antiforgery form from an independent owner browser.</summary>
    private static async Task<bool> SubmitAsync(ApplicationHttpFixture test, string code, CancellationToken token)
    {
        using var browser = IssuerEnvironment.CreateBrowserClient();
        var url = new Uri(test.Environment.Profile.Issuer, Reset);
        using var page = await browser.GetAsync(url, token);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var proof = IssuerEnvironment.InputValue(await page.Content.ReadAsStringAsync(token), Csrf);
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { [Code] = code, [Password] = NewPassword, [Csrf] = proof });
        using var response = await browser.PostAsync(url, form, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadAsStringAsync(token)).Contains(Success, StringComparison.Ordinal);
    }
}
