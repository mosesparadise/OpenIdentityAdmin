using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using IdentityPlatform.Tests.Fixtures;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Uses a separate recipient browser and the actual mailed proof to create an ordinary account.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class RegistrationBrowserTests(BootstrapFixture fixture)
{
    private const string Register = "Create an account", Address = "Email address", Check = "Check your email";
    private const string Code = "Registration code", Username = "Username", Password = "Password", Created = "Account created";
    private const string SignIn = "Sign in", Enter = "Enter", Alert = "error-summary", Focused = "() => document.activeElement?.id";
    private const string Light = "light", Dark = "dark", Folder = "public-registration", Short = "short";
    private const int Mobile = 320;

    /// <summary>Checks keyboard navigation, failure announcement, light and dark reflow, proof correction and a separate sign-in.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_RegistrationIsEnabled_When_TheRecipientChoosesCredentials_Then_TheyCanSignInIndependently(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var issuer = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true,
                registrationKey: RegistrationHttpTests.NewKey());
            var origin = issuer.Profile.Issuer;
            await using var visitor = await BrowserSession.CreateAsync(Mobile);
            var page = await visitor.Context.NewPageAsync();
            await page.GotoAsync(new Uri(origin, OrdinarySessionBrowser.Login).AbsoluteUri);
            await page.GetByRole(AriaRole.Link, new()
            {
                Name = Register
            }).PressAsync(Enter);
            await page.GetByLabel(Address).WaitForAsync();
            await OrdinarySessionJourney.InspectAsync(page, Light, Folder);
            await page.GetByLabel(Address).FillAsync(RecoveryMailbox.Address);
            await page.GetByLabel(Address).PressAsync(Enter);
            await page.GetByRole(AriaRole.Heading, new()
            {
                Name = Check
            }).WaitForAsync();
            var code = await RegistrationHttpTests.ReceiveAsync(issuer, issuer.Issuer.Account.Journey.Clock);
            await RequireRecipientAsync(origin, code);
            await page.GotoAsync(new Uri(origin, OrdinarySessionBrowser.Home).AbsoluteUri);
            Assert.Equal(OrdinarySessionBrowser.Login, new Uri(page.Url).AbsolutePath);
        });

    /// <summary>Completes in an independent context, checks error focus and explicitly signs in.</summary>
    private static async Task RequireRecipientAsync(Uri origin, string code)
    {
        await using var recipient = await BrowserSession.CreateAsync();
        var other = await recipient.Context.NewPageAsync();
        await other.GotoAsync(new Uri(origin, RegistrationHttpTests.Finish).AbsoluteUri);
        await OrdinarySessionJourney.InspectAsync(other, Dark, Folder);
        await CompleteAsync(other, code, Short);
        await other.GetByRole(AriaRole.Alert).WaitForAsync();
        // The alert can be visible while the deferred focus script is still loading.
        await other.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        Assert.Equal(Alert, await other.EvaluateAsync<string>(Focused));
        await BrowserAccessibility.RequireNoViolationsAsync(other);
        await CompleteAsync(other, code, RegistrationHttpTests.Password);
        await other.GetByRole(AriaRole.Heading, new()
        {
            Name = Created
        }).WaitForAsync();
        await other.GetByRole(AriaRole.Link, new()
        {
            Name = SignIn
        }).PressAsync(Enter);
        await OrdinarySessionJourney.SubmitAsync(other, RegistrationHttpTests.Owner, RegistrationHttpTests.Password);
        await other.GetByText(RegistrationHttpTests.Owner, new()
        {
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Fills the recipient form without retaining sensitive snapshots.</summary>
    private static async Task CompleteAsync(IPage page, string code, string password)
    {
        await page.GetByLabel(Code).FillAsync(code);
        await page.GetByLabel(Username).FillAsync(RegistrationHttpTests.Owner);
        await page.GetByLabel(Password, new()
        {
            Exact = true
        }).FillAsync(password);
        const string Post = "POST";
        const int Success = 200;
        var submit = page.GetByRole(AriaRole.Button, new()
        {
            Name = Register
        });
        var response = await page.RunAndWaitForResponseAsync(() => submit.PressAsync(Enter),
            candidate => candidate.Request.Method == Post && new Uri(candidate.Url).AbsolutePath == RegistrationHttpTests.Finish);
        Assert.Equal(Success, response.Status);
    }
}
