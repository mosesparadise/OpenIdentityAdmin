using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;
using static IdentityPlatform.Administrator.Tests.Features.Browser.OrdinaryPasskeyBrowserTests;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Requires real issuer proof and an actual administrator BFF callback without exposing credentials in evidence.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class AdministratorPasskeyBrowserTests(BootstrapFixture fixture)
{
    private const string Chromium = "chromium", Passkey = "Sign in with a passkey", Continue = "Continue with a passkey";
    private const string Fallback = "Use your password instead", Password = "Current password", Current = "Current app code";
    private const string Manage = "Manage passkey", Add = "Add passkey", Verified = "Passkey verified";
    private const string Light = "light", Dark = "dark", Unsupported = "[data-unsupported]";
    private const string SignIn = "Sign in", Activate = "Enter";
    private const int Width = 320;

    /// <summary>Checks both sign-in choices through the protected application and the no-script standalone fallback.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AnAdministrator_When_ChoosingAPasskey_Then_OnlyVerifiedProofFinishesTheApplicationLogin(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System));
            await using var browser = await BrowserSession.CreateAsync(Width);
            var page = await browser.Context.NewPageAsync();
            await BrowserHttpsJourney.BeginAsync(host, page);
            await PressAsync(page, AriaRole.Link, Passkey);
            await page.GetByText(Fallback).WaitForAsync();
            await InspectAsync(page, Light);
            await PressAsync(page, AriaRole.Link, Fallback);
            var password = new Uri(host.Profile.Issuer, BrowserIssuerHttp.Login).AbsoluteUri;
            await AdministratorBrowserEvidence.RequireRedirectAsync(page, password, () => BrowserHttpsJourney.PasswordAsync(host, page));
            await FactorAsync(host, page, BrowserIssuerHttp.Mfa);
            await BrowserHttpsJourney.FinishAsync(host, page);
            await page.GotoAsync(new Uri(host.Profile.Issuer, AdministratorJourney.Security).AbsoluteUri);
            await PressAsync(page, AriaRole.Link, Manage);
            await page.GetByLabel(Current).WaitForAsync();
            await InspectAsync(page, Dark);
            if (BrowserSession.Engine == Chromium)
            {
                await VerifyAsync(host, page);
            }
            await using var manual = await BrowserSession.CreateAsync(Width, javaScript: false);
            var fallback = await manual.Context.NewPageAsync();
            var login = new Uri(host.Profile.Issuer, AdministratorJourney.Login).AbsoluteUri;
            await fallback.GotoAsync(login);
            await PressAsync(fallback, AriaRole.Link, Passkey);
            await fallback.Locator(Unsupported).WaitForAsync();
            await NativeLinkObservation.FollowAsync(fallback, new Uri(login), Fallback, SignIn, link => link.PressAsync(Activate));
            await AdministratorBrowserEvidence.RequireRedirectAsync(fallback, login, () => BrowserHttpsJourney.PasswordAsync(host, fallback));
            await FactorAsync(host, fallback, AdministratorJourney.Mfa);
            await fallback.GetByText(Manage).WaitForAsync();
        });

    /// <summary>Uses an unused native code valid across a counter rollover and checks the exact verification redirect.</summary>
    private static async Task FactorAsync(BrowserHttpsFixture host, IPage page, string action)
    {
        const string Code = "Authenticator code", Verify = "Verify authenticator";
        var target = new Uri(host.Profile.Issuer, action).AbsoluteUri;
        var control = page.GetByLabel(Code);
        await control.WaitForAsync();
        await control.FillAsync(await IssuerContinuationProviderFixture.PrepareStableCodeAsync(host.Issuer.Account.Journey));
        await AdministratorBrowserEvidence.RequireRedirectAsync(page, target, () => PressAsync(page, AriaRole.Button, Verify));
    }

    /// <summary>Registers on the standalone issuer and follows a new application intent through PAR, callback and ID token validation.</summary>
    private static async Task VerifyAsync(BrowserHttpsFixture host, IPage page)
    {
        const int Exchanges = 2;
        await InstallDeviceAsync(page);
        var account = host.Issuer.Account.Journey;
        await page.GetByLabel(Password).FillAsync(account.Lease.Password);
        await page.GetByLabel(Current).FillAsync(await IssuerContinuationProviderFixture.PrepareStableCodeAsync(account));
        await PressAsync(page, AriaRole.Button, Add);
        await page.GetByText(PasskeyJourney.Changed).WaitForAsync();
        await BrowserHttpsJourney.BeginAsync(host, page);
        await PressAsync(page, AriaRole.Link, Passkey);
        await page.GetByText(Fallback).WaitForAsync();
        await RequireCancelledAsync(page);
        Assert.Equal(1, host.TokenRequests);
        var assertion = new Uri(host.Profile.Issuer, AdministratorPasskeyJourney.Entry).AbsoluteUri;
        await AdministratorBrowserEvidence.RequireRedirectAsync(page, assertion, () => PressAsync(page, AriaRole.Button, Continue));
        await BrowserHttpsJourney.FinishAsync(host, page);
        Assert.Equal(Exchanges, host.ParRequests);
        Assert.Equal(Exchanges, host.TokenRequests);
        await page.GotoAsync(new Uri(host.Profile.Issuer, AdministratorJourney.Security).AbsoluteUri);
        await page.GetByText(Verified).WaitForAsync();
        await InspectAsync(page, Light);
    }
}
