using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises ordinary issuer sign-in, recovery reauthentication and browser-local logout with two independent cookie jars.</summary>
internal static class OrdinarySessionJourney
{
    private const string Account = "/account", Login = "/account/sign-in", Username = "Username", Password = "Password";
    private const string Theme = "Theme", Light = "light", Dark = "dark", SignIn = "Sign in", SignOut = "Sign out", SignedOut = "You’re signed out";
    private const string Cancel = "Cancel", Recovery = "Recovery settings", CurrentPassword = "Current password", Enter = "Enter";
    private const string Invalid = "invalid-synthetic-password", Alert = "error-summary", Focused = "() => document.activeElement?.id";
    private const string NoOverflow = "() => document.documentElement.scrollWidth <= window.innerWidth";
    private const string ArtifactVariable = "IDENTITY_TEST_ARTIFACTS", DefaultRoot = "artifacts/tests/browser", Folder = "ordinary-account";
    private const string Separator = "-", ImageExtension = ".png";
    private const int Mobile = 320, Desktop = 1280;

    /// <summary>Uses a genuine ordinary owner's existing password on the issuer in two separate browser contexts.</summary>
    internal static async Task RequireAsync(BrowserHttpsFixture environment, string username, string password)
    {
        var home = new Uri(environment.Profile.Issuer, Account).AbsoluteUri;
        await using var first = await BrowserSession.CreateAsync(Mobile);
        await using var other = await BrowserSession.CreateAsync(Desktop);
        var page = await first.Context.NewPageAsync();
        var independent = await other.Context.NewPageAsync();
        await page.GotoAsync(home);
        Assert.Equal(Login, new Uri(page.Url).AbsolutePath);
        await InspectAsync(page, Light);
        await SubmitAsync(page, username, Invalid);
        await page.GetByRole(AriaRole.Alert).WaitForAsync();
        Assert.Equal(Alert, await page.EvaluateAsync<string>(Focused));
        await RequireCredentialFeedbackAsync(page);
        await BrowserAccessibility.RequireNoViolationsAsync(page);
        await SubmitAsync(page, username, password);
        await page.GetByText(username, new()
        {
            Exact = true
        }).WaitForAsync();
        await independent.GotoAsync(home);
        await InspectAsync(independent, Dark);
        await SubmitAsync(independent, username, password);
        await independent.GetByText(username, new()
        {
            Exact = true
        }).WaitForAsync();
        await VerifyLogoutAsync(page, home);
        await independent.ReloadAsync();
        await independent.GetByText(username, new()
        {
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Both empty fields must expose the same generic failure without identifying which credential failed.</summary>
    private static async Task RequireCredentialFeedbackAsync(IPage page)
    {
        const string Failure = "We couldn’t verify your account details.";
        foreach (var label in new[] { Username, Password })
        {
            var field = page.GetByLabel(label, new()
            {
                Exact = true
            });
            Assert.True(string.IsNullOrEmpty(await field.InputValueAsync()));
            await Assertions.Expect(field).ToHaveAccessibleNameAsync(label);
            await Assertions.Expect(field).ToHaveAccessibleDescriptionAsync(Failure);
        }
    }

    /// <summary>Submits using the labelled controls and keyboard while leaving the real antiforgery form intact.</summary>
    internal static async Task SubmitAsync(IPage page, string username, string password)
    {
        await page.GetByLabel(Username, new()
        {
            Exact = true
        }).FillAsync(username);
        await page.GetByLabel(Password, new()
        {
            Exact = true
        }).FillAsync(password);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = SignIn,
            Exact = true
        }).PressAsync(Enter);
    }

    /// <summary>Checks recovery still needs a password and cancelling the first confirmation leaves the account usable.</summary>
    private static async Task VerifyLogoutAsync(IPage page, string home)
    {
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Recovery
        }).ClickAsync();
        await page.GetByLabel(CurrentPassword, new()
        {
            Exact = true
        }).WaitForAsync();
        await page.GotoAsync(home);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = SignOut
        }).ClickAsync();
        await BrowserAccessibility.RequireNoViolationsAsync(page);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Cancel
        }).PressAsync(Enter);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = SignOut
        }).PressAsync(Enter);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = SignOut
        }).PressAsync(Enter);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = SignedOut
        }).WaitForAsync();
        await page.GotoAsync(home);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = SignIn
        }).WaitForAsync();
    }

    /// <summary>Checks reflow and accessibility and captures a public empty form before any account details are entered.</summary>
    internal static async Task InspectAsync(IPage page, string theme, string folder = Folder)
    {
        await page.GetByRole(AriaRole.Combobox, new()
        {
            Name = Theme
        }).SelectOptionAsync(theme);
        Assert.True(await page.EvaluateAsync<bool>(NoOverflow));
        await BrowserAccessibility.RequireNoViolationsAsync(page);
        var directory = Path.Combine(Environment.GetEnvironmentVariable(ArtifactVariable) ?? DefaultRoot, folder);
        Directory.CreateDirectory(directory);
        await page.ScreenshotAsync(new()
        {
            Path = Path.Combine(directory, BrowserSession.Engine + Separator + theme + ImageExtension),
            FullPage = true
        });
    }
}
