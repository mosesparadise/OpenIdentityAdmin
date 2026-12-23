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
    internal const string Actor = "2ad5c9b0-d145-48fc-9ad2-d1ea71267e90", User = "User", Accepted = "Accepted";
    private const string Search = "Search", Next = "Next page", Previous = "Previous page", Rows = "ol[aria-label='Audit events'] > li";
    private const string Forbidden = "You do not have permission to view audit history.";
    private const string Enter = "Enter", Described = "aria-describedby", IdHelp = "audit-help audit-error", Dates = "audit-dates audit-error";
    private const string From = "#from", Until = "#until", StartTime = "2026-01-01T00:00", TooLate = "2026-02-02T00:00";
    private const int PageSize = 25;

    /// <summary>Read real login records and ensure switching journals clears the old report and filters.</summary>
    private static async Task RequireSessionsAsync(IPage page)
    {
        const string journal = "Audit journal", transitions = "browser", mutations = "ticket", open = "Open report and export";
        const string established = "BrowserLoginEstablished", created = "TicketCreated", report = "Audit report";
        var select = page.GetByLabel(journal);
        await select.SelectOptionAsync(transitions);
        await Assertions.Expect(page.GetByLabel(ActorLabel)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Rows).Filter(new()
        {
            HasText = established
        }).First).ToBeVisibleAsync();
        await ClickAsync(page, open);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new()
        {
            Name = report
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(Rows).Filter(new()
        {
            HasText = established
        }).First).ToBeVisibleAsync();
        await select.SelectOptionAsync(mutations);
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new()
        {
            Name = report
        })).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Rows).Filter(new()
        {
            HasText = created
        }).First).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(Rows).Filter(new()
        {
            HasText = established
        })).ToHaveCountAsync(0);
        await select.SelectOptionAsync(string.Empty);
        await Assertions.Expect(page.GetByLabel(ActorLabel)).ToHaveValueAsync(string.Empty);
    }

    /// <summary>Filter tied records, revisit the first page, and ensure a denied refresh removes every previously visible record.</summary>
    internal static async Task RequireAsync(IPage page, GovernanceScenario scenario, Func<IPage, Task> presentation)
    {
        await SeedAsync(scenario);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Auditor);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Audit,
            Exact = true
        }).ClickAsync();
        await RequireInvalidAsync(page);
        await RequireSessionsAsync(page);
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
        await AuditReportJourney.TraceAsync(page, presentation);
        await Assertions.Expect(rows).ToHaveCountAsync(1);
        await ClickAsync(page, Previous);
        await Assertions.Expect(rows).ToHaveCountAsync(PageSize);
        await AuditReportJourney.ExportAsync(page);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Identity);
        await AuditReportJourney.DenyAsync(page);
        await Assertions.Expect(rows).ToHaveCountAsync(0);
        await ClickAsync(page, Search);
        await Assertions.Expect(page.GetByText(Forbidden)).ToBeVisibleAsync();
        await Assertions.Expect(rows).ToHaveCountAsync(0);
        await GrantState.SetMembershipsAsync(scenario, GrantCases.Platform);
    }

    /// <summary>Seed two UTC dates and a shared reference linked to an earlier event.</summary>
    private static async Task SeedAsync(GovernanceScenario scenario)
    {
        await using var scope = scenario.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var correlation = Guid.NewGuid();
        var now = scenario.Journey.Clock.Now;
        db.AddRange(Enumerable.Range(0, PageSize + 1).Select(index => new SecurityAuditIntent
        {
            Event = Created,
            ActorType = User,
            ActorId = Actor,
            TargetType = User,
            TargetId = Guid.NewGuid().ToString(),
            Outcome = Accepted,
            OccurredAt = (index == PageSize ? now.AddDays(-1) : now).ToUnixTimeSeconds(),
            CorrelationId = index == PageSize ? Guid.NewGuid() : correlation,
            RelatedCorrelationId = index == PageSize ? correlation : null
        }));
        AuditReportJourney.Seed(db, now);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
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
            var actor = page.GetByLabel(ActorLabel);
            await actor.FillAsync(canary);
            await actor.PressAsync(Enter);
            await Assertions.Expect(actor).ToBeFocusedAsync();
            await Assertions.Expect(actor).ToHaveAttributeAsync(Described, IdHelp);
            await Assertions.Expect(page.GetByText(invalid)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0);
            await actor.FillAsync(Actor);
            await Assertions.Expect(page.GetByText(invalid)).ToHaveCountAsync(0);
            await Assertions.Expect(actor).ToBeFocusedAsync();
            await page.Locator(From).FillAsync(StartTime);
            await ClickAsync(page, Search);
            var until = page.Locator(Until);
            await Assertions.Expect(until).ToBeFocusedAsync();
            await Assertions.Expect(until).ToHaveAttributeAsync(Described, Dates);
            await until.FillAsync(TooLate);
            await Assertions.Expect(until).ToHaveAttributeAsync(Described, Dates);
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0);
            Assert.False(sent);
        }
        finally
        {
            page.Request -= observe;
        }
    }

    /// <summary>Use each visible navigation or search control by its accessible name.</summary>
    internal static Task ClickAsync(IPage page, string label) =>
        page.GetByRole(AriaRole.Button, new()
        {
            Name = label,
            Exact = true
        }).ClickAsync();
}
