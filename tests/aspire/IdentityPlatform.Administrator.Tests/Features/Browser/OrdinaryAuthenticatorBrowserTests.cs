using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Completes the authenticator lifecycle over HTTPS without capturing images of private screens.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class OrdinaryAuthenticatorBrowserTests(BootstrapFixture fixture)
{
    private const string Connect = "Set up an authenticator app", Enable = "Turn on two-step verification", Seed = "Setup key";
    private const string Password = "Current password", Current = "Current app code", NewCode = "New app code";
    private const string Recover = "Lost your device? Use a recovery code", Backup = "Recovery code", Replace = "Replace authenticator app";
    private const string Saved = "Save your recovery codes", Codes = ".recovery-codes code", Enabled = "Two-step verification is on.";
    private const string Continue = "Verify and sign in", SignIn = "Sign in", Enter = "Enter", Theme = "Theme", Light = "light", Dark = "dark";
    private const string Focused = "() => document.activeElement?.id", Alert = "error-summary";
    private const string Fits = "() => document.documentElement.scrollWidth <= window.innerWidth";
    private const int Width = 320;

    /// <summary>Checks keyboard operation, accessible errors, mobile reflow, one-time output and sign-in after recovery.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AnOrdinaryOwner_When_AnAppIsLost_Then_TheVerifiedReplacementCanSignIn(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true);
            await OrdinarySessionCandidates.SeedAsync(host, AuthenticatorEvidence.Owner);
            await using var mobile = await BrowserSession.CreateAsync(Width);
            var page = await mobile.Context.NewPageAsync();
            await page.GotoAsync(new Uri(host.Profile.Issuer, OrdinarySessionBrowser.Login).AbsoluteUri);
            await SignInAsync(page);
            await PressAsync(page, AriaRole.Link, Connect);
            var seed = await page.GetByLabel(Seed).InputValueAsync();
            await InspectAsync(page, Light);
            await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
            await page.GetByLabel(NewCode).FillAsync(FactorOracle.InvalidCode(seed));
            await PressAsync(page, AriaRole.Button, Enable);
            await page.GetByRole(AriaRole.Alert).WaitForAsync();
            Assert.Equal(Alert, await page.EvaluateAsync<string>(Focused));
            await InspectAsync(page, Dark);
            await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
            await page.GetByLabel(NewCode).FillAsync(AuthenticatorEvidence.Fresh(seed));
            await PressAsync(page, AriaRole.Button, Enable);
            var recovery = await ReadCodesAsync(page);
            await RecoverAsync(page, recovery);
        });

    /// <summary>Checks the independent backup path before submitting a new password and app proof.</summary>
    private static async Task RecoverAsync(IPage page, string recovery)
    {
        await PressAsync(page, AriaRole.Link, SignIn);
        await SignInAsync(page);
        await PressAsync(page, AriaRole.Link, Recover);
        var seed = await page.GetByLabel(Seed).InputValueAsync();
        await InspectAsync(page, Light);
        var code = AuthenticatorEvidence.Fresh(seed);
        await page.GetByLabel(Backup, new()
        {
            Exact = true
        }).FillAsync(recovery);
        await page.GetByLabel(NewCode).FillAsync(code);
        await PressAsync(page, AriaRole.Button, Replace);
        var replacement = await ReadCodesAsync(page);
        Assert.True(recovery != replacement);
        await PressAsync(page, AriaRole.Link, SignIn);
        await SignInAsync(page);
        await VerifyFeedbackAsync(page, seed);
        await InspectAsync(page, Dark);
        await page.GetByLabel(Current).FillAsync(AuthenticatorEvidence.Fresh(seed, code));
        await PressAsync(page, AriaRole.Button, Continue);
        await page.GetByText(Enabled).WaitForAsync();
        await InspectAsync(page, Light);
    }

    /// <summary>Check the empty code field before and after rejection without retaining any submitted value.</summary>
    private static async Task VerifyFeedbackAsync(IPage page, string seed)
    {
        const string Instructions = "Enter the six-digit code from your authenticator app. If you just used a code, wait for the next one.";
        const string Failure = "We couldn’t verify this code. Use a fresh code or start sign-in again.";
        const string Rejection = Instructions + " " + Failure;
        var field = page.GetByLabel(Current);
        await Assertions.Expect(field).ToHaveAccessibleDescriptionAsync(Instructions);
        await field.FillAsync(FactorOracle.InvalidCode(seed));
        await PressAsync(page, AriaRole.Button, Continue);
        await page.GetByRole(AriaRole.Alert).WaitForAsync();
        Assert.Equal(Alert, await page.EvaluateAsync<string>(Focused));
        Assert.True(string.IsNullOrEmpty(await field.InputValueAsync()));
        await Assertions.Expect(field).ToHaveAccessibleDescriptionAsync(Rejection);
    }

    /// <summary>Requires the account password again on each return to sign-in.</summary>
    private static Task SignInAsync(IPage page) =>
        OrdinarySessionJourney.SubmitAsync(page, AuthenticatorEvidence.Owner, AuthenticatorEvidence.Credential);

    /// <summary>Uses accessible names and keyboard activation throughout.</summary>
    private static Task PressAsync(IPage page, AriaRole role, string name) =>
        page.GetByRole(role, new()
        {
            Name = name,
            Exact = true
        }).PressAsync(Enter);

    /// <summary>Reads just one code from the private response after checking the full count.</summary>
    private static async Task<string> ReadCodesAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Saved
        }).WaitForAsync();
        await InspectAsync(page, Dark);
        var codes = page.Locator(Codes);
        Assert.Equal(AuthenticatorEvidence.Count, await codes.CountAsync());
        return await codes.First.InnerTextAsync();
    }

    /// <summary>Applies automated accessibility checks without writing screenshots, traces or HTML to evidence.</summary>
    private static async Task InspectAsync(IPage page, string theme)
    {
        await page.GetByRole(AriaRole.Combobox, new()
        {
            Name = Theme
        }).SelectOptionAsync(theme);
        Assert.True(await page.EvaluateAsync<bool>(Fits));
        await BrowserAccessibility.RequireNoViolationsAsync(page);
    }
}
