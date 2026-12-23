using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Infrastructure.Features.Users;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the actual shipped deletion and job views with a native disabled target and a separate production worker host.</summary>
internal static class DeletionBrowserJourney
{
    private const string Description = "aria-describedby";
    private const string ExpectedDescription = "deletion-confirm deletion-target deletion-effect";
    private const string Target = "#deletion-target";
    private const string KnownError = "#known-error";
    private const string InvalidId = "bad/path";
    private const string Invalid = "aria-invalid";
    private const string TrueValue = "true";
    private const string UserId = "User ID", Review = "Review deletion", Continue = "Continue to confirmation", Cancel = "Cancel deletion";
    private const string Confirm = "Permanently delete account", Reload = "Reload deletion review", Status = "Check deletion job";
    private const string Back = "Back to users", Refresh = "Refresh job status", Enter = "Enter", Pending = "Pending", Completed = "Completed";
    private const string Stale = "The account changed. Reload and review it before deleting.";
    private const string JobHeading = "Deletion job", Search = "Search", SearchLabel = "Username starts with", Name = "profile-test-renamed";
    private const string Empty = "No matching users";
    private const string Version = "etag", Match = "if-match";
    private static readonly TimeSpan WorkerDeadline = TimeSpan.FromSeconds(45), Interval = TimeSpan.FromMilliseconds(50);

    /// <summary>Enters by known ID, cancels with the keyboard, recovers a stale review, and observes the pending job before starting cleanup.</summary>
    internal static async Task RequireAsync(BrowserHttpsFixture environment, string provider, IPage page, string id, Func<IPage, Task> presentation)
    {
        var target = DeletionWire.Path(id, direct: false);
        var job = target + DeletionWire.Job;
        await CorrectTargetAsync(page, id);
        await ObserveAsync(page, Review, HttpMethod.Get, target + DeletionWire.Review, HttpStatusCode.OK);
        await CheckConfirmationAsync(page, id, presentation);
        await UserDirectoryData.LockAsync(environment.Issuer.Account, id);
        await ObserveAsync(page, Confirm, HttpMethod.Delete, target, HttpStatusCode.PreconditionFailed);
        await Assertions.Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync(Stale);
        var current = await ObserveAsync(page, Reload, HttpMethod.Get, target + DeletionWire.Review, HttpStatusCode.OK);
        await Button(page, Continue).PressAsync(Enter);
        var result = await ObserveAsync(page, Confirm, HttpMethod.Delete, target, HttpStatusCode.Accepted);
        Assert.Equal(await current.HeaderValueAsync(Version), await result.Request.HeaderValueAsync(Match));
        await StateAsync(page, Pending);
        await presentation(page);
        await CompleteAsync(environment, provider, id);
        await ObserveAsync(page, Refresh, HttpMethod.Get, job, HttpStatusCode.OK);
        await StateAsync(page, Completed);
        await ObserveAsync(page, Back, HttpMethod.Get, UserDirectoryData.BrowserCollection, HttpStatusCode.OK);
        await page.GetByRole(AriaRole.Textbox, new()
        {
            Name = SearchLabel,
            Exact = true
        }).FillAsync(Name);
        await ObserveAsync(page, Search, HttpMethod.Get, UserDirectoryData.BrowserCollection, HttpStatusCode.OK);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Empty,
            Exact = true
        }).WaitForAsync();
        await Field(page).FillAsync(id);
        await ObserveAsync(page, Status, HttpMethod.Get, job, HttpStatusCode.OK);
        await StateAsync(page, Completed);
        await ObserveAsync(page, Back, HttpMethod.Get, UserDirectoryData.BrowserCollection, HttpStatusCode.OK);
        Assert.Equal(0, await page.GetByRole(AriaRole.Table).GetByText(id, new()
        {
            Exact = true
        }).CountAsync());
    }

    /// <summary>Checks the linked target, safe initial focus and keyboard cancellation before confirming again.</summary>
    private static async Task CheckConfirmationAsync(IPage page, string id, Func<IPage, Task> presentation)
    {
        await Button(page, Continue).PressAsync(Enter);
        await Assertions.Expect(Button(page, Cancel)).ToBeFocusedAsync();
        await Assertions.Expect(Button(page, Confirm)).ToHaveAttributeAsync(Description, ExpectedDescription);
        await Assertions.Expect(page.Locator(Target)).ToContainTextAsync(id);
        await presentation(page);
        await Button(page, Cancel).PressAsync(Enter);
        await Assertions.Expect(Button(page, Continue)).ToBeFocusedAsync();
        await Button(page, Continue).PressAsync(Enter);
    }

    /// <summary>Requires actionable feedback for an invalid path segment before allowing a known-ID review.</summary>
    private static async Task CorrectTargetAsync(IPage page, string id)
    {
        var error = page.Locator(KnownError);
        await Field(page).FillAsync(InvalidId);
        await Assertions.Expect(Field(page)).ToHaveAttributeAsync(Invalid, TrueValue);
        await Assertions.Expect(error).ToBeVisibleAsync();
        await Assertions.Expect(Button(page, Review)).ToBeDisabledAsync();
        await Field(page).FillAsync(id);
        await Assertions.Expect(error).ToBeHiddenAsync();
    }

    /// <summary>Starts real Worker composition and observes durable completion on a separate native context before a fresh browser read.</summary>
    private static async Task CompleteAsync(BrowserHttpsFixture environment, string provider, string id)
    {
        var actor = environment.Issuer.Account;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(WorkerDeadline);
        await using var worker = GrantWorkerTests.CreateHost(provider, actor.Journey.Lease.RuntimeConnection, actor.Journey.Clock);
        await worker.StartAsync(deadline.Token);
        try
        {
            await using var scope = actor.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            while (true)
            {
                var state = await db.Set<AccountDeletionJob>().AsNoTracking().Where(row => row.SubjectId == id).Select(row => row.State).SingleAsync(deadline.Token);
                Assert.NotEqual(AccountDeletionState.InterventionRequired, state);
                if (state == AccountDeletionState.Completed)
                {
                    break;
                }
                await Task.Delay(Interval, deadline.Token);
            }
        }
        finally { await worker.StopAsync(TestContext.Current.CancellationToken); }
    }

    /// <summary>Observes the actual same-origin network request activated by the named keyboard control.</summary>
    private static async Task<IResponse> ObserveAsync(IPage page, string action, HttpMethod method, string path, HttpStatusCode status)
    {
        var response = await page.RunAndWaitForResponseAsync(() => Button(page, action).PressAsync(Enter),
            candidate => candidate.Request.Method == method.Method && new Uri(candidate.Url).AbsolutePath == path);
        Assert.Equal((int)status, response.Status);
        return response;
    }

    /// <summary>Selects a unique accessible action by its complete name.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Selects the common known-user control available when directory access is restricted.</summary>
    private static ILocator Field(IPage page) => page.GetByRole(AriaRole.Textbox, new() { Name = UserId, Exact = true });

    /// <summary>Waits for the exact announced job state inside the accessible deletion region.</summary>
    private static Task StateAsync(IPage page, string expected) =>
        Assertions.Expect(page.GetByRole(AriaRole.Region, new()
        {
            Name = JobHeading
        }).GetByRole(AriaRole.Status)).ToHaveTextAsync(expected);
}
