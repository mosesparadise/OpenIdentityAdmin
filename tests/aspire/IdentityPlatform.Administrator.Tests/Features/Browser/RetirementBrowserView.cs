using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Uses shipped permanent-retirement confirmation and retained-list navigation, including actual logout and fresh password/MFA.</summary>
internal static class RetirementBrowserView
{
    internal const string Completed = "Revocation completed. The application remains permanently retired with history retained.";
    internal const string Unknown = "The application may already be permanently retired and revocation accepted.";
    internal const string Suffix = "/retirement";
    internal const string Collection = "/bff/api/v1/applications/";
    private const string Applications = "/applications";
    private const string RetiredPath = "/retired-applications";
    private const string RetiredNavigation = "Retired applications";
    private const string Details = "View details for ";
    private const string Action = "Retire application";
    private const string Submit = "Permanently retire application";
    private const string Cancel = "Cancel";
    private const string Heading = "#editor-heading";
    private const string Confirmation = "#lifecycle-confirm";
    private const string Reason = "#lifecycle-reason";
    private const string Security = "security";
    private const string Enter = "Enter";
    private const string Permanent = "Permanently retired managed application";
    private const string JobReference = "Job reference: ";
    private static readonly string[] ForbiddenActions = ["Edit application", "Replace secret", "Clone application", "Re-enable application", Action, "Revoke grants"];

    /// <summary>Verifies unchecked confirmation, cancellation focus, required validation and responsive themes before one explicit send.</summary>
    internal static async Task PrepareAsync(IPage page, BrowserHttpsFixture environment, ApplicationEditorRegistration registration)
    {
        await GrantRecoveryView.OpenAsync(page, environment.Profile.ClientUri, registration);
        await Button(page, Action).ClickAsync();
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        Assert.False(await page.Locator(Confirmation).IsCheckedAsync());
        await Button(page, Cancel).ClickAsync();
        await Assertions.Expect(Button(page, Action)).ToBeFocusedAsync();
        await Button(page, Action).ClickAsync();
        await Button(page, Submit).PressAsync(Enter);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToBeFocusedAsync();
        await GrantRecoveryView.PresentationAsync(page);
        await page.Locator(Reason).SelectOptionAsync(Security);
        const string Description = "aria-describedby";
        const string Effects = "lifecycle-identity lifecycle-effect";
        const string Problems = Effects + " lifecycle-confirm-error";
        const string Space = "Space";
        var confirm = page.Locator(Confirmation);
        Assert.False(await confirm.IsCheckedAsync());
        await Assertions.Expect(confirm).ToHaveAttributeAsync(Description, Problems);
        await page.GetByRole(AriaRole.Alert).GetByRole(AriaRole.Link).PressAsync(Enter);
        await Assertions.Expect(confirm).ToBeFocusedAsync();
        await confirm.PressAsync(Space);
        await Assertions.Expect(confirm).ToBeFocusedAsync();
        await Assertions.Expect(confirm).ToHaveAttributeAsync(Description, Effects);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
    }

    /// <summary>Sends only through the keyboard-activated shipped form.</summary>
    internal static Task SendAsync(IPage page) => Button(page, Submit).PressAsync(Enter);

    /// <summary>Requires exclusion from normal navigation and loads terminal details from the separate retained list.</summary>
    internal static async Task OpenAsync(IPage page, BrowserHttpsFixture environment, ApplicationEditorRegistration registration, Guid job)
    {
        const string Results = "#application-state";
        const string Registered = "Registered applications";
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Applications).AbsoluteUri);
        await Assertions.Expect(page.Locator(Results)).ToHaveTextAsync(Registered);
        await Assertions.Expect(Button(page, Details + registration.ClientId)).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = RetiredNavigation,
            Exact = true
        }).ClickAsync();
        await RequireRetainedAsync(page, environment, registration, job);
    }

    /// <summary>Uses the recovery link in the interrupted editor and checks the original job before any sign-out.</summary>
    internal static async Task RecoverAsync(IPage page, BrowserHttpsFixture environment, ApplicationEditorRegistration registration, Guid job)
    {
        const string Recovery = "#editor-problem-help";
        await page.Locator(Recovery).GetByRole(AriaRole.Link, new()
        {
            Name = RetiredNavigation,
            Exact = true
        }).PressAsync(Enter);
        await RequireRetainedAsync(page, environment, registration, job);
    }

    /// <summary>Distinguishes permanent retirement from the separate asynchronous revocation outcome.</summary>
    internal static async Task AcceptedAsync(IPage page)
    {
        const string Title = "Application permanently retired";
        const string ConfirmationText = "#editor-confirmation";
        const string Accepted = "Grant revocation was accepted. Check the recorded job for progress.";
        await Assertions.Expect(page.Locator(Heading)).ToHaveTextAsync(Title);
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(ConfirmationText)).ToHaveTextAsync(Accepted);
    }

    /// <summary>Both navigation paths must reach the same retained identity with no active application actions.</summary>
    private static async Task RequireRetainedAsync(IPage page, BrowserHttpsFixture environment, ApplicationEditorRegistration registration, Guid job)
    {
        await Assertions.Expect(page).ToHaveURLAsync(new Uri(environment.Profile.ClientUri, RetiredPath).AbsoluteUri);
        await Button(page, Details + registration.ClientId).ClickAsync();
        await Assertions.Expect(page.GetByText(Permanent, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(JobReference + job, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        foreach (var action in ForbiddenActions)
        {
            await Assertions.Expect(Button(page, action)).ToHaveCountAsync(0);
        }
    }

    /// <summary>Destroys transient page state, performs actual issuer logout, then fresh password/MFA before recovering the same retained identity.</summary>
    internal static async Task<ApplicationGrantBrowserEvidence.NativeRow[]> ReloginAsync(IPage page, BrowserHttpsFixture environment, ApplicationEditorRegistration registration, Guid job)
    {
        await page.ReloadAsync();
        await OpenAsync(page, environment, registration, job);
        var before = await ApplicationGrantBrowserEvidence.SnapshotAsync(environment);
        await BrowserHttpsJourney.LogoutAsync(environment, page, issuer: true);
        await page.GotoAsync((await BrowserLogoutJourney.LinkAsync(environment, page)).AbsoluteUri);
        await BrowserLogoutJourney.ConfirmAsync(environment, page);
        var signedOut = await ApplicationGrantBrowserEvidence.SnapshotAsync(environment);
        Assert.Equal(before.Length, signedOut.Length);
        RetirementBrowserNative.Preserved(before, signedOut);
        await ApplicationAccessFixture.SignInAsync(environment, page);
        var added = await RetirementBrowserNative.AddedAsync(environment, registration.Id, signedOut);
        await OpenAsync(page, environment, registration, job);
        return added;
    }

    /// <summary>Uses exact accessible button names without injecting request keys or application state.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
