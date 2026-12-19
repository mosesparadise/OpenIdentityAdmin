using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using static IdentityPlatform.Administrator.Tests.Features.Browser.OrdinaryPasskeyBrowserTests;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Crosses real sites and completes each change through the visible local confirmation with strict issuer cookies.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class FederationBrowserTests(BootstrapFixture fixture)
{
    private const string Light = "light";
    private const string Dark = "dark";
    private const string Link = "Link identity";
    private const string Login = "Use external sign-in";
    private const string External = "/account/external";
    private const string Verify = "Verify and sign in";
    private const string Remove = "Remove link";
    private const string Manage = "Manage external sign-in", Continue = "Continue to 127.0.0.1";
    private const string Return = "Return to sign-in", Current = "Current app code", Password = "Current password";
    private const int Width = 320;

    /// <summary>Confirms link, sign-in and local removal by keyboard without exposing the provider token to the application.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AnEnrolledOwner_When_CrossingSites_Then_TheyCanConfirmUseAndRemoveTheirLink(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var external = new ExternalProvider();
            await external.StartAsync();
            await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true,
                clock: new FactorClock(TimeProvider.System), configureIssuer: external.Configure);
            var id = await OrdinarySessionCandidates.SeedAsync(host, AuthenticatorEvidence.Owner);
            await using var browser = await BrowserSession.CreateAsync(Width);
            var page = await browser.Context.NewPageAsync();
            await page.GotoAsync(new Uri(host.Profile.Issuer, OrdinarySessionBrowser.Login).AbsoluteUri);
            var (seed, used) = await EnrollAsync(page);
            await PressAsync(page, AriaRole.Link, Manage);
            await InspectAsync(page, Light);
            await PressAsync(page, AriaRole.Button, Continue);
            await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
            await page.GetByLabel(Current).FillAsync(used.Last());
            await PressAsync(page, AriaRole.Button, Link);
            await PressAsync(page, AriaRole.Link, Return);
            await PressAsync(page, AriaRole.Link, Login);
            await PressAsync(page, AriaRole.Button, Continue);
            await page.GetByLabel(Current).WaitForAsync();
            await InspectAsync(page, Dark);
            var accepted = used.ToHashSet(StringComparer.Ordinal);
            await FillUnusedCodeAsync(page, seed, accepted);
            var target = new Uri(host.Profile.Issuer, External).AbsoluteUri;
            await AdministratorBrowserEvidence.RequireRedirectAsync(page, target, () => PressAsync(page, AriaRole.Button, Verify));
            await page.WaitForURLAsync(new Uri(host.Profile.Issuer, OrdinarySessionBrowser.Home).AbsoluteUri);
            await PressAsync(page, AriaRole.Link, Manage);
            await page.GetByLabel(Password).FillAsync(AuthenticatorEvidence.Credential);
            await FillUnusedCodeAsync(page, seed, accepted);
            await PressAsync(page, AriaRole.Button, Remove);
            await page.GetByRole(AriaRole.Status).WaitForAsync();
            Assert.Equal(2, external.Requests);
            await using var scope = host.IssuerServices.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            Assert.False(await db.Set<IdentityUserLogin<string>>().AnyAsync(row => row.UserId == id, TestContext.Current.CancellationToken));
        });

    /// <summary>Waits for an unused time step when enrollment and subsequent confirmations share a short interval.</summary>
    private static async Task FillUnusedCodeAsync(IPage page, string seed, HashSet<string> accepted)
    {
        await FactorOracle.PrepareUnusedCodeAsync(seed, accepted, TestContext.Current.CancellationToken, validAfterRollover: true);
        var code = FactorOracle.AvailableCode(seed, accepted, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), validAfterRollover: true);
        Assert.NotNull(code);
        accepted.Add(code);
        await page.GetByLabel(Current).FillAsync(code);
    }
}
