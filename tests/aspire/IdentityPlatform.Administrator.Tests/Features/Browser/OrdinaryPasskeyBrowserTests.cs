using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises real discoverable WebAuthn in Chromium and the usable manual route in both browser engines.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class OrdinaryPasskeyBrowserTests(BootstrapFixture fixture)
{
    private const string Chromium = "chromium", Enter = "Enter", Passkey = "Sign in with a passkey", Continue = "Continue with a passkey";
    private const string PasswordLink = "Use your password instead", Password = "Current password", Current = "Current app code";
    private const string Connect = "Set up an authenticator app", Seed = "Setup key", NewCode = "New app code";
    private const string Enable = "Turn on two-step verification", SignIn = "Sign in", Verify = "Verify and sign in";
    private const string Manage = "Manage passkey", Add = "Add passkey", Replace = "Replace passkey", Theme = "Theme";
    private const string Fits = "() => document.documentElement.scrollWidth <= window.innerWidth", Light = "light", Dark = "dark";
    private const int Width = 320;
    private const string Unsupported = "[data-unsupported]";

    /// <summary>Checks keyboard access, mobile reflow and both themes on the issuer. Never records a private account page.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AnOrdinaryOwner_When_ChoosingAPasskey_Then_DeviceVerificationAndManualFallbackAreAvailable(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true, clock: new FactorClock(TimeProvider.System));
            await OrdinarySessionCandidates.SeedAsync(host, AuthenticatorEvidence.Owner);
            await using var browser = await BrowserSession.CreateAsync(Width);
            var page = await browser.Context.NewPageAsync();
            var login = new Uri(host.Profile.Issuer, OrdinarySessionBrowser.Login).AbsoluteUri;
            await page.GotoAsync(login);
            await PressAsync(page, AriaRole.Link, Passkey);
            await page.GetByText(PasswordLink).WaitForAsync();
            await InspectAsync(page, Light);
            await PressAsync(page, AriaRole.Link, PasswordLink);
            var (seed, used) = await EnrollAsync(page);
            await PressAsync(page, AriaRole.Link, Manage);
            await page.GetByLabel(Current).WaitForAsync();
            await InspectAsync(page, Dark);
            if (BrowserSession.Engine == Chromium)
            {
                await VerifyAsync(page, used.Last());
            }
            await using var manual = await BrowserSession.CreateAsync(Width, javaScript: false);
            var fallback = await manual.Context.NewPageAsync();
            await fallback.GotoAsync(login);
            await PressAsync(fallback, AriaRole.Link, Passkey);
            await fallback.Locator(Unsupported).WaitForAsync();
            await PressAsync(fallback, AriaRole.Link, PasswordLink);
            await fallback.WaitForURLAsync(login);
            await RequireRedirectAsync(fallback, login, () => SubmitPasswordAsync(fallback));
            var accepted = used.ToHashSet(StringComparer.Ordinal);
            await FactorOracle.PrepareUnusedCodeAsync(seed, accepted, TestContext.Current.CancellationToken, validAfterRollover: true);
            var proof = FactorOracle.AvailableCode(seed, accepted, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), validAfterRollover: true);
            await fallback.GetByLabel(Current).FillAsync(proof!);
            await PressAsync(fallback, AriaRole.Button, Verify);
            await fallback.GetByText(Manage).WaitForAsync();
        });

    /// <summary>Uses a disposable CTAP2 authenticator with resident credentials, presence and user verification.</summary>
    private static async Task VerifyAsync(IPage page, string next)
    {
        await InstallDeviceAsync(page);
        await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
        await page.GetByLabel(Current).FillAsync(next);
        await PressAsync(page, AriaRole.Button, Add);
        await page.GetByText(PasskeyJourney.Changed).WaitForAsync();
        await PressAsync(page, AriaRole.Link, SignIn);
        await PressAsync(page, AriaRole.Link, Passkey);
        await RequireCancelledAsync(page);
        await PressAsync(page, AriaRole.Button, Continue);
        await PressAsync(page, AriaRole.Link, Manage);
        await page.GetByText(Replace).WaitForAsync();
        await InspectAsync(page, Light);
    }

    /// <summary>Enables a user-verified resident credential in this disposable Chromium tab.</summary>
    internal static async Task InstallDeviceAsync(IPage page)
    {
        const string EnableDevice = "WebAuthn.enable", AddDevice = "WebAuthn.addVirtualAuthenticator", Options = "options";
        const string Protocol = "ctap2", Transport = "internal";
        var cdp = await page.Context.NewCDPSessionAsync(page);
        await cdp.SendAsync(EnableDevice);
        await cdp.SendAsync(AddDevice, new()
        {
            [Options] = new
            {
                protocol = Protocol,
                transport = Transport,
                hasResidentKey = true,
                hasUserVerification = true,
                isUserVerified = true,
                automaticPresenceSimulation = true
            }
        });
    }

    /// <summary>Simulates a cancelled device prompt once, then restores the real browser before passwordless sign-in.</summary>
    internal static async Task RequireCancelledAsync(IPage page)
    {
        const string CancelOnce = """
            () => {
              const store = navigator.credentials;
              store.get = () => {
                delete store.get;
                return Promise.reject(new DOMException("Cancelled", "NotAllowedError"));
              };
            }
            """;
        const string Focused = "() => document.activeElement?.getAttribute('role') === 'alert'";
        await page.EvaluateAsync(CancelOnce);
        await PressAsync(page, AriaRole.Button, Continue);
        await page.GetByRole(AriaRole.Alert).WaitForAsync();
        Assert.True(await page.EvaluateAsync<bool>(Focused));
        await InspectAsync(page, Dark);
    }

    /// <summary>Completes the prerequisite without bypassing password or app authentication.</summary>
    private static async Task<(string, string[])> EnrollAsync(IPage page)
    {
        await SubmitPasswordAsync(page);
        await PressAsync(page, AriaRole.Link, Connect);
        var seed = await page.GetByLabel(Seed).InputValueAsync();
        var first = AuthenticatorEvidence.Fresh(seed);
        await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
        await page.GetByLabel(NewCode).FillAsync(first);
        await PressAsync(page, AriaRole.Button, Enable);
        await PressAsync(page, AriaRole.Link, SignIn);
        await SubmitPasswordAsync(page);
        var second = AuthenticatorEvidence.Fresh(seed, first);
        await page.GetByLabel(Current).FillAsync(second);
        await PressAsync(page, AriaRole.Button, Verify);
        return (seed, [first, second, AuthenticatorEvidence.Fresh(seed, first, second)]);
    }

    /// <summary>Submits the real password form without tracing input values.</summary>
    private static Task SubmitPasswordAsync(IPage page) =>
        OrdinarySessionJourney.SubmitAsync(page, AuthenticatorEvidence.Owner, AuthenticatorEvidence.Credential);

    /// <summary>Observes the protected POST and its redirect without recording form values, headers or navigation secrets.</summary>
    internal static async Task RequireRedirectAsync(IPage page, string target, Func<Task> submit)
    {
        const string Post = "POST";
        var response = await page.RunAndWaitForResponseAsync(submit, item => item.Request.Method == Post && item.Url == target);
        Assert.Equal((int)System.Net.HttpStatusCode.Redirect, response.Status);
    }

    /// <summary>Uses exact accessible names for keyboard-only navigation.</summary>
    internal static Task PressAsync(IPage page, AriaRole role, string name) =>
        page.GetByRole(role, new()
        {
            Name = name,
            Exact = true
        }).PressAsync(Enter);

    /// <summary>Validates accessibility without capturing enrollment options or credentials.</summary>
    internal static async Task InspectAsync(IPage page, string theme)
    {
        await page.GetByRole(AriaRole.Combobox, new()
        {
            Name = Theme
        }).SelectOptionAsync(theme);
        Assert.True(await page.EvaluateAsync<bool>(Fits));
        await BrowserAccessibility.RequireNoViolationsAsync(page);
    }
}
