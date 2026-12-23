using System.Text.Json;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Playwright;
using static IdentityPlatform.Administrator.Tests.Features.Browser.AuditBrowserJourney;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Inspect actual locally downloaded files and recheck authorization with one genuine browser session.</summary>
internal static class AuditReportJourney
{
    private const string Open = "Open report and export", Close = "Back to events", Reset = "Show all events";
    private const string Trace = "Trace reference", TraceRelated = "Trace related reference", Days = ".audit-days button";
    private const string Selection = "Selected events (26)", Single = "Selected events (1)", Complete = "All matches (26)";
    private const string Action = "Action", Search = "Search", Choose = "Events by action", Updated = "UserProfileUpdated";
    private const string More = "Show more events", ReportRows = "ol[aria-label='Audit events'] > li";
    private const string Pressed = "aria-pressed", Yes = "true", No = "false", Heading = "#audit-results";
    private const string Revealed = "#audit-event-10", DownloadScope = "#download-scope", Excluded = "Older matches outside the latest 100 events are excluded.";
    private const int Expanded = 20;
    private const string Limit = "Latest 100 matches. More events exist.", Subset = "Selected events (75)";
    private const string Json = "Download JSON", Csv = "Download CSV", JsonFile = "audit-events.json", CsvFile = "audit-events.csv";
    private const string Denied = "You do not have permission to view audit history.", Enter = "Enter";
    private const string Target = "Registration", Canary = "private-canary", ActorField = "actorId", Events = "events";
    private const string Scope = "sampleSize", Truncated = "truncated", EndOfLine = "\r\n";
    private const string ActionField = "action", TargetField = "targetId";
    private const char Quote = '"';
    private const int Extra = 75, Maximum = 100;
    private static readonly string[] Columns = ["occurredAt", "action", "outcome", "actorType", ActorField, "targetType", "targetId", "correlation", "relatedCorrelation"];
    private static readonly string[] Envelope = ["from", "until", Scope, Truncated, Events];

    /// <summary>Add private targets under another action so the broad report has 101 matches and the narrow search still has 26.</summary>
    internal static void Seed(PlatformDbContext db, DateTimeOffset now) =>
        db.AddRange(Enumerable.Range(0, Extra).Select(_ => new SecurityAuditIntent
        {
            Event = Updated,
            ActorType = User,
            ActorId = Actor,
            TargetType = Target,
            TargetId = Canary,
            Outcome = Accepted,
            OccurredAt = now.ToUnixTimeSeconds()
        }));

    /// <summary>Start on page two, select an earlier UTC date and follow its reference to the linked events across both pages.</summary>
    internal static async Task TraceAsync(IPage page, Func<IPage, Task> presentation)
    {
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Open
        }).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Complete)).ToBeVisibleAsync();
        var day = page.Locator(Days).First;
        await day.PressAsync(Enter);
        await Assertions.Expect(day).ToHaveAttributeAsync(Pressed, Yes);
        await Assertions.Expect(page.GetByText(Single)).ToBeFocusedAsync();
        await presentation(page);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = TraceRelated
        }).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Selection)).ToBeFocusedAsync();
        await Assertions.Expect(day).ToHaveAttributeAsync(Pressed, No);
        await Assertions.Expect(page.GetByRole(AriaRole.Button, new()
        {
            Name = Trace
        }).First).ToBeVisibleAsync();
        await ClickAsync(page, Reset);
        await ClickAsync(page, Close);
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
    }

    /// <summary>Confirm the ceiling and compare the selected rows, including null redacted identifiers, in both file formats.</summary>
    internal static async Task ExportAsync(IPage page)
    {
        await page.GetByLabel(Action, new()
        {
            Exact = true
        }).SelectOptionAsync(string.Empty);
        await ClickAsync(page, Search);
        await ClickAsync(page, Open);
        await Assertions.Expect(page.GetByText(Limit)).ToBeVisibleAsync();
        var choice = page.GetByLabel(Choose);
        await choice.FocusAsync();
        await choice.SelectOptionAsync(Updated);
        await Assertions.Expect(choice).ToBeFocusedAsync();
        await Assertions.Expect(page.GetByText(Subset)).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(DownloadScope)).ToContainTextAsync(Excluded);
        await ClickAsync(page, More);
        await Assertions.Expect(page.Locator(Revealed)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(ReportRows)).ToHaveCountAsync(Expanded);
        using var document = JsonDocument.Parse(await DownloadAsync(page, Json, JsonFile));
        var root = document.RootElement;
        Assert.Equal(Envelope, root.EnumerateObject().Select(pair => pair.Name));
        Assert.Equal(Maximum, root.GetProperty(Scope).GetInt32());
        Assert.True(root.GetProperty(Truncated).GetBoolean());
        var rows = root.GetProperty(Events).EnumerateArray().ToArray();
        Assert.Equal(Extra, rows.Length);
        var csv = await DownloadAsync(page, Csv, CsvFile);
        var lines = csv.Split(EndOfLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join(',', Columns), lines[0]);
        Assert.Equal(rows.Length + 1, lines.Length);
        foreach (var (index, row) in rows.Index())
        {
            Assert.Equal(Columns, row.EnumerateObject().Select(pair => pair.Name));
            Assert.Equal(Actor, row.GetProperty(ActorField).GetString());
            Assert.Equal(Updated, row.GetProperty(ActionField).GetString());
            Assert.Equal(JsonValueKind.Null, row.GetProperty(TargetField).ValueKind);
            Assert.Equal(string.Join(',', Columns.Select(column => Quote + (row.GetProperty(column).GetString() ?? string.Empty) + Quote)), lines[index + 1]);
        }
    }

    /// <summary>Check Playwright's browser download and remove its disposable local copy on every outcome.</summary>
    private static async Task<string> DownloadAsync(IPage page, string label, string name)
    {
        var download = await page.RunAndWaitForDownloadAsync(() => ClickAsync(page, label));
        try
        {
            Assert.Equal(name, download.SuggestedFilename);
            await using var stream = await download.CreateReadStreamAsync();
            using var reader = new StreamReader(stream);
            var contents = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
            Assert.DoesNotContain(Canary, contents);
            return contents;
        }
        finally
        {
            await download.DeleteAsync();
        }
    }

    /// <summary>A revoked grant must block the download even when a reviewed result is still on screen.</summary>
    internal static async Task DenyAsync(IPage page)
    {
        var saved = false;
        EventHandler<IDownload> observe = (_, _) => saved = true;
        page.Download += observe;
        try
        {
            await ClickAsync(page, Json);
            await Assertions.Expect(page.GetByText(Denied)).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText(Subset)).ToHaveCountAsync(0);
            await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
            await Assertions.Expect(page.Locator(DownloadScope)).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new()
            {
                Name = Json
            })).ToHaveCountAsync(0);
            await Assertions.Expect(page.GetByRole(AriaRole.Button, new()
            {
                Name = Csv
            })).ToHaveCountAsync(0);
            Assert.False(saved);
        }
        finally
        {
            page.Download -= observe;
        }
    }
}
