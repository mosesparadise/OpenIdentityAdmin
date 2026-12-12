using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.AccountRecovery;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks password admission across two issuer roots without charging the separate mailbox proof.</summary>
internal static class RecoveryPasswordEvidence
{
    private const string Account = "/account/recovery/account", Confirm = "/account/recovery/confirm-address";
    private const string Username = "username", Password = "password", Email = "email", Code = "code";
    private const string Verified = "You signed in to your recovery settings.", Denied = "We couldn’t verify your account details.";
    private const string Unknown = "unknown-recovery-owner", Confirmed = "Your recovery email is confirmed.";

    /// <summary>Starts with a full three-attempt sign-in window and one recorded native failure.</summary>
    internal static async Task RequireSharedLimitAsync(BrowserHttpsFixture issuer, OrdinarySessionBrowser first, OrdinarySessionBrowser second,
        FactorClock clock, string id, string name, string password)
    {
        await OrdinarySessionEvidence.RequireFailuresAsync(issuer, id, 1);
        Assert.False(await VerifyAsync(second, name, password, RecoveryMailbox.Address));
        await OrdinarySessionEvidence.RequireFailuresAsync(issuer, id, 1);
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<RecoveryRequest>().AnyAsync(row => row.UserId == id, TestContext.Current.CancellationToken));

        clock.Now += TimeSpan.FromMinutes(1);
        Assert.True(await VerifyAsync(first, name, password, RecoveryMailbox.Address));
        Assert.False(await VerifyAsync(second, Unknown, password));
        var last = await Task.WhenAll(VerifyAsync(first, name, password), VerifyAsync(second, name, password));
        Assert.Single(last, accepted => accepted);
        await second.SignInAsync(name, password, accepted: false);
        await ConfirmAsync(issuer, clock, first);
        await second.RequireAnonymousAsync();
    }

    /// <summary>Consumes the final slot on a peer and checks the existing session after recovery is denied.</summary>
    internal static async Task RequireSessionSurvivesAsync(OrdinarySessionBrowser peer, OrdinarySessionBrowser session, string name, string password)
    {
        Assert.False(await VerifyAsync(peer, Unknown, password));
        Assert.False(await VerifyAsync(session, name, password));
        await session.RequireHomeAsync(name);
    }

    /// <summary>Requires the same generic failure for unknown names and exhausted valid credentials.</summary>
    private static async Task<bool> VerifyAsync(OrdinarySessionBrowser browser, string name, string password, string email = "")
    {
        var fields = await browser.FormAsync(Account);
        fields[Username] = name;
        fields[Password] = password;
        fields[Email] = email;
        using var response = await browser.PostAsync(Account, fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var accepted = await OrdinarySessionBrowser.ContainsAsync(response, Verified);
        Assert.Equal(!accepted, await OrdinarySessionBrowser.ContainsAsync(response, Denied));
        return accepted;
    }

    /// <summary>Delivers and redeems a valid address confirmation while password attempts are exhausted.</summary>
    private static async Task ConfirmAsync(BrowserHttpsFixture issuer, FactorClock clock, OrdinarySessionBrowser browser)
    {
        const int DeadlineSeconds = 20;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(DeadlineSeconds));
        using var mailbox = new RecoveryMailbox();
        var relay = mailbox.Start(issuer.Profile.Issuer);
        using var worker = new RecoveryMailWorker(issuer.IssuerServices.GetRequiredService<IServiceScopeFactory>(), relay, clock,
            NullLogger<RecoveryMailWorker>.Instance);
        var pending = mailbox.ReceiveAsync(deadline.Token, new Uri(issuer.Profile.Issuer, Confirm));
        Assert.True(await worker.DispatchAsync(deadline.Token));
        var fields = await browser.FormAsync(Confirm);
        fields[Code] = await pending;
        using var response = await browser.PostAsync(Confirm, fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, Confirmed));
    }
}
