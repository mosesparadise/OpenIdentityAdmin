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
    private const string Validity = "Validity", Expiring = "Expiring", Count = "#inventory-count", Filtered = "Showing 1 of 3 certificates";
    private const string Heading = "#inventory-heading", Totals = ".inventory .health-counts", Fingerprints = ".inventory code";
    private const string Certificate = "Certificate", Spki = "Public key (SPKI)", Expanded = ".inventory details[open]";
    private const int Purposes = 3, Identifiers = 2, FingerprintSize = 64;

    /// <summary>Filter without losing alerts, expand public fingerprints during accessibility checks and withdraw live authority.</summary>
    internal static async Task RunAsync(BrowserHttpsFixture environment, IPage page)
    {
        var account = environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Route).AbsoluteUri);
        var rows = page.Locator(Rows);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
        await FiltersAsync(page, rows);
        await FingerprintsAsync(page, rows.First);
        await UserDirectoryBrowserTests.RequirePresentationAsync(page);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        var refresh = page.GetByRole(AriaRole.Button, new()
        {
            Name = Refresh
        });
        await refresh.PressAsync(Enter);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToContainTextAsync(Denied);
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Fingerprints)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Totals)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByLabel(Validity)).ToHaveCountAsync(0);
        await Assertions.Expect(page.GetByText(Alert)).ToHaveCountAsync(0);
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        await refresh.PressAsync(Enter);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Expanded)).ToHaveCountAsync(0);
    }

    /// <summary>Local filters narrow the displayed list without changing full-inventory expiry counts or guidance.</summary>
    private static async Task FiltersAsync(IPage page, ILocator rows)
    {
        var totals = page.Locator(Totals);
        var all = await totals.InnerTextAsync();
        var purpose = Filter(page, Purpose);
        var role = Filter(page, Role);
        var validity = Filter(page, Validity);
        await purpose.SelectOptionAsync(Encryption);
        await validity.FocusAsync();
        await validity.SelectOptionAsync(Expiring);
        await Assertions.Expect(validity).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(Count)).ToHaveTextAsync(Filtered);
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await role.SelectOptionAsync(Retiring);
        await Assertions.Expect(page.GetByText(Empty)).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByText(Alert)).ToBeVisibleAsync();
        Assert.Equal(all, await totals.InnerTextAsync());
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Clear
        }).PressAsync(Enter);
        await Assertions.Expect(rows).ToHaveCountAsync(Purposes);
        foreach (var control in new[] { purpose, role, validity })
        {
            await Assertions.Expect(control).ToHaveValueAsync(string.Empty);
        }
    }

    /// <summary>Targets a single labelled inventory filter independently of summary text.</summary>
    private static ILocator Filter(IPage page, string name) => page.GetByLabel(name, new() { Exact = true });

    /// <summary>Verify the two public identifiers only inside an explicit disclosure without printing their values.</summary>
    private static async Task FingerprintsAsync(IPage page, ILocator row)
    {
        var fingerprints = row.Locator(Digests);
        await Assertions.Expect(page.Locator(Expanded)).ToHaveCountAsync(0);
        await row.Locator(Details).PressAsync(Enter);
        await Assertions.Expect(fingerprints.First).ToBeVisibleAsync();
        await Assertions.Expect(row.GetByText(Certificate, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(row.GetByText(Spki)).ToBeVisibleAsync();
        Assert.Equal(Identifiers, await fingerprints.CountAsync());
        Assert.All(await fingerprints.AllTextContentsAsync(), value =>
            Assert.True(value.Length == FingerprintSize && value.All(char.IsAsciiHexDigitUpper)));
    }
}
