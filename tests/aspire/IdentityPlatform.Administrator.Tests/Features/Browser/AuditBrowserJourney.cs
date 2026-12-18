using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the shipped audit workspace using one real session and live membership changes.</summary>
internal static class AuditBrowserJourney
{
    private const string Audit = "Audit history", Action = "Action", ActorLabel = "Actor ID", Created = "UserCreated";
    private const string Actor = "2ad5c9b0-d145-48fc-9ad2-d1ea71267e90", User = "User", Accepted = "Accepted";
    private const string Search = "Search", Next = "Next page", Previous = "Previous page", Rows = "ol[aria-label='Audit events'] > li";
    private const string Forbidden = "You do not have permission to view audit history.";
    private const int PageSize = 25;

    /// <summary>Filter tied records, revisit the first page, and ensure a denied refresh removes every previously visible record.</summary>
    internal static async Task RequireAsync(IPage page, GovernanceScenario scenario, Func<IPage, Task> presentation)
    {
        await using var scope = scenario.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.AddRange(Enumerable.Range(0, PageSize + 1).Select(_ => new SecurityAuditIntent
        {
            Event = Created,
            ActorType = User,
            ActorId = Actor,
            TargetType = User,
            TargetId = Guid.NewGuid().ToString(),
            Outcome = Accepted,
            OccurredAt = scenario.Journey.Clock.Now.ToUnixTimeSeconds()
        }));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Auditor);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Audit,
            Exact = true
        }).ClickAsync();
        await RequireInvalidAsync(page);
        await page.GetByLabel(ActorLabel).FillAsync(Actor);
        await page.GetByLabel(Action, new()
        {
            Exact = true
        }).SelectOptionAsync(Created);
        await ClickAsync(page, Search);
        var rows = page.Locator(Rows);
        await Assertions.Expect(rows).ToHaveCountAsync(PageSize);
        await Assertions.Expect(rows.Last).ToContainTextAsync(Actor);
        await ClickAsync(page, Next);
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await Assertions.Expect(rows.First).ToContainTextAsync(Actor);
        Assert.DoesNotContain(Actor, page.Url);
        await presentation(page);
        await ClickAsync(page, Previous);
        await Assertions.Expect(rows).ToHaveCountAsync(PageSize);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Identity);
        await ClickAsync(page, Search);
        await Assertions.Expect(page.GetByText(Forbidden)).ToBeVisibleAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(0);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Platform);
    }

    /// <summary>Never put a pasted non-ID in the URL, even for an otherwise authorized search.</summary>
    private static async Task RequireInvalidAsync(IPage page)
    {
        const string canary = "private-canary", invalid = "Enter a nonzero GUID for each ID or leave it blank.";
        var sent = false;
        EventHandler<IRequest> observe = (_, request) => sent |= request.Url.Contains(canary, StringComparison.Ordinal);
        page.Request += observe;
        try
        {
            await page.GetByLabel(ActorLabel).FillAsync(canary);
            await ClickAsync(page, Search);
            await Assertions.Expect(page.GetByText(invalid)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0);
            Assert.False(sent);
        }
        finally
        {
            page.Request -= observe;
        }
    }

    /// <summary>Use each visible navigation or search control by its accessible name.</summary>
    private static Task ClickAsync(IPage page, string label) =>
        page.GetByRole(AriaRole.Button, new()
        {
            Name = label,
            Exact = true
        }).ClickAsync();
}
