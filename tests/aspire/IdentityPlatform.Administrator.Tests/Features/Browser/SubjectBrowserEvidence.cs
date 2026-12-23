using IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Core.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Features.ApplicationGrants;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Confirm from the actual Access workspace, rediscover by user and verify real hosted cleanup.</summary>
internal static class SubjectBrowserEvidence
{
    private const string Directory = "/grants", User = "#subject", Review = "Review all grants", Reason = "#subject-reason";
    private const string Security = "security-review", Confirm = "Confirm revoke all grants", Enter = "Enter";
    private const string Queued = "Queued ·", Complete = "Completed ·", Back = "Back to authorizations";
    private const string JobId = "#subject-job-id", Padded = " padded", Feedback = "aria-describedby", Error = "subject-error";
    private const string Suspend = "Confirm suspend preapproval";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(45), Interval = TimeSpan.FromMilliseconds(100);

    /// <summary>Require an explicit decision before starting the actual worker. Recover the job independently of list visibility.</summary>
    internal static async Task RequireAsync(BrowserHttpsFixture environment, IPage page, string provider)
    {
        var account = environment.Issuer.Account;
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Directory).AbsoluteUri);
        await ReviewAsync(page, Padded);
        await Assertions.Expect(page.Locator(User)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(User)).ToHaveAttributeAsync(Feedback, Error);
        await ReviewAsync(page, account.ActorId);
        await page.Locator(Reason).SelectOptionAsync(Security);
        await WorkspacePresentation.RequireStateAsync(page);
        await Button(page, Confirm).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Queued)).ToBeVisibleAsync();
        await Assertions.Expect(Button(page, Confirm)).ToHaveCountAsync(0);
        Assert.True(Guid.TryParse(await page.Locator(JobId).InnerTextAsync(), out var submitted));
        await Button(page, Back).PressAsync(Enter);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(Limit);
        await using var worker = GrantWorkerTests.CreateHost(provider, account.Journey.Lease.RuntimeConnection, account.Journey.Clock);
        await worker.StartAsync(deadline.Token);
        await using var scope = account.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var jobs = db.Set<SubjectGrantJob>().AsNoTracking().Where(row => row.Subject == account.ActorId);
        while (!(await jobs.AnyAsync(row => row.State == GrantJobState.Succeeded, deadline.Token)))
        {
            await Task.Delay(Interval, deadline.Token);
        }
        await worker.StopAsync(deadline.Token);
        var done = await jobs.SingleAsync(deadline.Token);
        Assert.Equal(submitted, done.Id);
        Assert.True(done.Processed > 0);
        Assert.Equal(done.Total, done.Processed);
        await ReviewAsync(page, account.ActorId);
        await Assertions.Expect(page.GetByText(Complete)).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(JobId)).ToHaveTextAsync(done.Id.ToString());
        await Assertions.Expect(Button(page, Suspend)).ToBeVisibleAsync();
        await WorkspacePresentation.RequireStorageAsync(page);
    }

    /// <summary>Use the exact user form with no client filters or local job state.</summary>
    private static async Task ReviewAsync(IPage page, string subject)
    {
        await page.Locator(User).FillAsync(subject);
        await Button(page, Review).PressAsync(Enter);
    }

    /// <summary>Target the accessible action rather than a layout selector.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
