using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.ConfigurationHealth;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Verify the shipped configuration dashboard against a new device application under changing persisted authority.</summary>
internal static class DashboardBrowserJourney
{
    private const string Invalid = "private-canary", Description = "aria-describedby", Feedback = "application-help application-error";
    private const string Error = "#application-error", Clean = "No open findings", Results = "#health-results";
    private const string Cancel = "Cancel", Label = "check-", Context = "-description", Impact = "Run all five rules";
    private const string ReadOnly = "Your current access allows viewing results only.";
    private const string Dashboard = "/configuration-health", Check = "Check now for ", Confirm = "Confirm check";
    private const string Enter = "Enter", Escape = "Escape", Post = "POST", Evaluation = "/evaluations", Csrf = "X-CSRF-TOKEN";
    private const string Rows = ".health li", Application = "Application ID", Filter = "Apply filters", History = ".health-history summary";
    private const string Completed = "Check completed.", Resolved = "Invalid scope reference · Resolved", Reason = "InvalidScopeReference";
    private const string Audit = "View audit history for ", Target = "Target ID", Event = "ApplicationConfigurationEvaluated";
    private const string Details = "View application ", Display = "Meeting room display", DetailsField = ".application-detail-grid dd";
    private const string Open = "1 open finding", Proof = "If-Match";

    /// <summary>Exercise filters, keyboard cancellation and confirmation, visual states and independently authorized follow-through.</summary>
    internal static async Task RunAsync(BrowserHttpsFixture environment, IPage page, string id)
    {
        var account = environment.Issuer.Account;
        var instant = account.Journey.Clock.Now.ToUnixTimeSeconds();
        await using (var scope = account.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var job = new ConfigurationJob { ApplicationId = id };
            job.CompleteInteractive(Guid.Empty, instant);
            db.AddRange(job, ConfigurationIssue.Open(id, Reason, instant));
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
        var url = new Uri(environment.Profile.ClientUri, Dashboard).AbsoluteUri;
        await OpenAsync(page, url, id, Open);
        await ConfirmAsync(page, id);
        await page.Locator(Rows).Filter(new()
        {
            HasText = id
        }).Locator(History).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Resolved)).ToBeVisibleAsync();
        await UserDirectoryBrowserTests.RequirePresentationAsync(page);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Details + id
        }).PressAsync(Enter);
        await Assertions.Expect(page.Locator(DetailsField).Filter(new()
        {
            HasText = Display
        })).ToBeVisibleAsync();
        await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
        await OpenAsync(page, url, id, id);
        await Assertions.Expect(page.GetByText(ReadOnly)).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new()
        {
            Name = Check + id
        })).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Audit + id
        }).PressAsync(Enter);
        await Assertions.Expect(page.GetByLabel(Target)).ToHaveValueAsync(id);
        await Assertions.Expect(page.GetByText(Event, new()
        {
            Exact = true
        }).Last).ToBeVisibleAsync();
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
    }

    /// <summary>Ensure a filter change clears the old page before the exact new target appears.</summary>
    private static async Task OpenAsync(IPage page, string url, string id, string evidence)
    {
        await page.GotoAsync(url);
        var input = page.GetByLabel(Application, new()
        {
            Exact = true
        });
        await CorrectAsync(page, input, id);
        await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Filter
        }).PressAsync(Enter);
        await Assertions.Expect(page.Locator(Rows)).ToContainTextAsync(evidence);
    }

    /// <summary>Rejects malformed IDs locally and keeps rows hidden until the corrected filter is applied.</summary>
    private static async Task CorrectAsync(IPage page, ILocator input, string id)
    {
        var sent = false;
        EventHandler<IRequest> observe = (_, request) => sent |= request.Url.Contains(Invalid, StringComparison.Ordinal);
        page.Request += observe;
        try
        {
            await input.FillAsync(Invalid);
            await input.PressAsync(Enter);
            await Assertions.Expect(input).ToBeFocusedAsync();
            await Assertions.Expect(input).ToHaveAttributeAsync(Description, Feedback);
            await Assertions.Expect(page.Locator(Error)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(Rows)).ToHaveCountAsync(0);
            await input.FillAsync(id);
            await Assertions.Expect(page.Locator(Error)).ToHaveCountAsync(0);
            await Assertions.Expect(input).ToBeFocusedAsync();
            Assert.False(sent);
        }
        finally { page.Request -= observe; }
    }

    /// <summary>Checks safe default focus and associates the command with the actual application and evaluation effects.</summary>
    private static async Task RequireDialogAsync(IPage page, string id, ILocator confirm)
    {
        var dialog = page.GetByRole(AriaRole.Dialog);
        await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new()
        {
            Name = Cancel,
            Exact = true
        })).ToBeFocusedAsync();
        await Assertions.Expect(confirm).ToHaveAttributeAsync(Description, Label + id + Context);
        await Assertions.Expect(dialog).ToContainTextAsync(id);
        await Assertions.Expect(dialog).ToContainTextAsync(Impact);
    }

    /// <summary>Require an explicit second action, a single conditional POST and a refreshed observation.</summary>
    private static async Task ConfirmAsync(IPage page, string id)
    {
        var check = page.GetByRole(AriaRole.Button, new()
        {
            Name = Check + id
        });
        var sends = 0;
        // Count only the new single-target operation.
        void Count(object? sender, IRequest request)
        {
            if (request.Method == Post && request.Url.EndsWith(Evaluation, StringComparison.Ordinal))
            {
                Interlocked.Increment(ref sends);
            }
        }
        page.Request += Count;
        try
        {
            await check.PressAsync(Enter);
            await page.GetByRole(AriaRole.Dialog).PressAsync(Escape);
            await Assertions.Expect(check).ToBeFocusedAsync();
            Assert.Equal(0, sends);
            await check.PressAsync(Enter);
            var confirm = page.GetByRole(AriaRole.Button, new()
            {
                Name = Confirm
            });
            await RequireDialogAsync(page, id, confirm);
            var response = await page.RunAndWaitForResponseAsync(() => confirm.PressAsync(Enter),
                result => result.Request.Method == Post && result.Url.EndsWith(id + Evaluation, StringComparison.Ordinal));
            Assert.Equal((int)HttpStatusCode.OK, response.Status);
            Assert.False(string.IsNullOrEmpty(await response.Request.HeaderValueAsync(Csrf)));
            Assert.False(string.IsNullOrEmpty(await response.Request.HeaderValueAsync(Proof)));
            await Assertions.Expect(page.GetByText(Completed, new()
            {
                Exact = true
            })).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(Results)).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator(Rows)).ToContainTextAsync(Clean);
            Assert.Equal(1, sends);
        }
        finally { page.Request -= Count; }
    }
}
