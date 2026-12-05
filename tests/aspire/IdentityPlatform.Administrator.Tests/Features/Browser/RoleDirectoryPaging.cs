using System.Globalization;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Verifies both paging directions, focus restoration and loss of role access in an isolated, populated browser fixture.</summary>
internal static class RoleDirectoryPaging
{
    private const string Prefix = "TestRole", Format = "D2", First = "TestRole01", Last = "TestRole26";
    private const string Label = "Role name starts with", Search = "Search", Next = "Next", Previous = "Previous";
    private const string Focused = "#role-state:focus", Directory = "Role directory", Custom = "Custom";
    private const int Count = 26;

    /// <summary>Seeds ordinary native roles, finds a full first page and a single remaining row, and verifies the same cookie after grant withdrawal.</summary>
    internal static async Task VerifyAsync(IPage page, GovernanceScenario scenario, Func<IPage, Task> checkPresentation)
    {
        await using var scope = scenario.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var names = Enumerable.Range(1, Count).Select(n => Prefix + n.ToString(Format, CultureInfo.InvariantCulture));
        database.Roles.AddRange(names.Select(name => new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() }));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await RoleDirectoryBrowserJourney.RequireAsync(page);
        await page.GetByLabel(Label, new()
        {
            Exact = true
        }).FillAsync(Prefix);
        await SelectAsync(page, Search, First);
        await SelectAsync(page, Next, Last);
        Assert.True(await page.GetByRole(AriaRole.Button, new()
        {
            Name = Next,
            Exact = true
        }).IsDisabledAsync());
        await checkPresentation(page);
        await SelectAsync(page, Previous, First);
        await RoleDirectoryBrowserJourney.CreateAsync(page, allowed: false);
        await GrantState.RemoveClaimAsync(scenario, GrantCases.Auditor, RoleDirectoryBrowserJourney.ReadGrant);
        await RoleDirectoryBrowserJourney.RequireDeniedAsync(page);
    }

    /// <summary>Uses the visible button then waits for the expected custom role and completion focus.</summary>
    private static async Task SelectAsync(IPage page, string button, string expected)
    {
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = button,
            Exact = true
        }).ClickAsync();
        var cell = page.GetByRole(AriaRole.Cell, new()
        {
            Name = expected,
            Exact = true
        });
        var row = page.GetByRole(AriaRole.Row).Filter(new()
        {
            Has = cell
        });
        await row.GetByRole(AriaRole.Cell, new()
        {
            Name = Custom,
            Exact = true
        }).WaitForAsync();
        await page.Locator(Focused).Filter(new()
        {
            HasText = Directory
        }).WaitForAsync();
    }
}
