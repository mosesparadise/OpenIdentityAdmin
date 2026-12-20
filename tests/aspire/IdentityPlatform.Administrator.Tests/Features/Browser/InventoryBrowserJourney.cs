using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercise the shipped inventory, including retained authorization, public details and keyboard navigation.</summary>
internal static class InventoryBrowserJourney
{
    private const string Route = "/key-inventory", Rows = ".inventory li", Details = "summary", Digests = "code";
    private const string Enter = "Enter", Purpose = "Purpose", Encryption = "Encryption", Role = "Configured role", Retiring = "Retiring";
    private const string Clear = "Clear filters", Refresh = "Refresh inventory", Empty = "No certificates match these filters.";
    private const string Alert = "Review active certificates with the issuer operator now.", Denied = "permission";
    private const int Purposes = 3, Identifiers = 2, FingerprintSize = 64;

    /// <summary>Filter without losing alerts, expand public fingerprints during accessibility checks and withdraw live authority.</summary>
    internal static async Task RunAsync(BrowserHttpsFixture environment, IPage page)
    {
        var account = environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Route).AbsoluteUri);
        var rows = page.Locator(Rows);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
        await page.GetByLabel(Purpose, new()
        {
            Exact = true
        }).SelectOptionAsync(Encryption);
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await page.GetByLabel(Role, new()
        {
            Exact = true
        }).SelectOptionAsync(Retiring);
        await Assertions.Expect(page.GetByText(Empty)).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(Alert)).ToBeVisibleAsync();
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Clear
        }).PressAsync(Enter);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
        await rows.First.Locator(Details).PressAsync(Enter);
        var fingerprints = rows.First.Locator(Digests);
        await Assertions.Expect(fingerprints.First).ToBeVisibleAsync();
        Assert.Equal(Identifiers, await fingerprints.CountAsync());
        Assert.All(await fingerprints.AllTextContentsAsync(), value => Assert.Equal(FingerprintSize, value.Length));
        await UserDirectoryBrowserTests.RequirePresentationAsync(page);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        var refresh = page.GetByRole(AriaRole.Button, new()
        {
            Name = Refresh
        });
        await refresh.PressAsync(Enter);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync(Denied);
        await Assertions.Expect(rows).ToHaveCountAsync(0);
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        await refresh.PressAsync(Enter);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
    }
}
