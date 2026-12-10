using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using IdentityPlatform.Tests.Fixtures;
using IdentityPlatform.Worker.Features.Recovery;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Verifies an ordinary owner's recovery address in an independent real browser with an actual loopback email.</summary>
internal static class RecoverySettingsBrowserJourney
{
    private const string Account = "/account/recovery/account", Name = "browser-recovery-owner", Credential = "browser-synthetic-password";
    private const string Username = "Username", Password = "Current password", Email = "Recovery email (optional)", SignIn = "Sign in";
    private const string Link = "Confirm recovery email", Code = "Email confirmation code", Submit = "Confirm email", Done = "Your recovery email is confirmed.";
    private const string AntiforgeryCookie = "__Host-pilot-antiforgery";
    private const int ReceiveSeconds = 20;

    /// <summary>Checks an account-only password submission, follows the issuer confirmation page and enters the separately delivered code.</summary>
    internal static async Task RequireAsync(BrowserHttpsFixture environment)
    {
        var token = TestContext.Current.CancellationToken;
        await SeedAsync(environment, token);
        await using var owner = await BrowserSession.CreateAsync();
        var page = await owner.Context.NewPageAsync();
        await page.GotoAsync(new Uri(environment.Profile.Issuer, Account).AbsoluteUri);
        await page.GetByLabel(Username).FillAsync(Name);
        await page.GetByLabel(Password).FillAsync(Credential);
        await page.GetByLabel(Email).FillAsync(RecoveryMailbox.Address);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = SignIn,
            Exact = true
        }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Link,
            Exact = true
        }).ClickAsync();
        var code = await ReceiveAsync(environment, token);
        await page.GetByLabel(Code).FillAsync(code);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Submit,
            Exact = true
        }).ClickAsync();
        await page.GetByText(Done, new()
        {
            Exact = true
        }).WaitForAsync();
        var cookies = await owner.Context.CookiesAsync();
        Assert.All(cookies, cookie => Assert.Equal(AntiforgeryCookie, cookie.Name));
        await OrdinarySessionJourney.RequireAsync(environment, Name, Credential);
    }

    /// <summary>Models a pre-existing ordinary password and unconfirmed address using the issuer's configured native hasher.</summary>
    private static async Task SeedAsync(BrowserHttpsFixture environment, CancellationToken token)
    {
        await using var scope = environment.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var owner = new PlatformUser
        {
            UserName = Name,
            NormalizedUserName = Name.ToUpperInvariant(),
            Email = RecoveryMailbox.Address,
            NormalizedEmail = RecoveryMailbox.Address.ToUpperInvariant(),
            LockoutEnabled = true
        };
        owner.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<PlatformUser>>().HashPassword(owner, Credential);
        db.Add(owner);
        await db.SaveChangesAsync(token);
    }

    /// <summary>Runs the worker with the issuer fixture clock and delivers one synthetic private message.</summary>
    private static async Task<string> ReceiveAsync(BrowserHttpsFixture environment, CancellationToken token)
    {
        using var mailbox = new RecoveryMailbox();
        var mail = mailbox.Start(environment.Profile.Issuer);
        using var worker = new RecoveryMailWorker(environment.IssuerServices.GetRequiredService<IServiceScopeFactory>(), mail,
            environment.Issuer.Account.Journey.Clock, NullLogger<RecoveryMailWorker>.Instance);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(ReceiveSeconds));
        var pending = mailbox.ReceiveAsync(deadline.Token);
        Assert.True(await worker.DispatchAsync(deadline.Token));
        return await pending;
    }
}
