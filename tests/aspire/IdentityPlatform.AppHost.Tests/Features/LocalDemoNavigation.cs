using System.Runtime.ExceptionServices;
using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features;

/// <summary>Owns one form action and one exact-destination navigation under their distinct, nonrenewing browser budgets.</summary>
internal static class LocalDemoNavigation
{
    internal const int ActionTimeoutMilliseconds = 15000;
    internal const int NavigationTimeoutMilliseconds = 20000;

    /// <summary>Preserves the demo's action and navigation defaults for all other browser operations.</summary>
    internal static void Configure(IBrowserContext context)
    {
        context.SetDefaultTimeout(ActionTimeoutMilliseconds);
        context.SetDefaultNavigationTimeout(NavigationTimeoutMilliseconds);
    }

    /// <summary>Check canonical browser TLS and the new listener once, before introducing credentials from the previous run.</summary>
    internal static async Task RequireFreshOriginAsync(IPage page, string health)
    {
        const string NotReady = "Fresh browser readiness failed.";
        const string Healthy = "Healthy";
        if ((await page.Context.CookiesAsync()).Count != 0)
        {
            throw new InvalidOperationException(NotReady);
        }
        var response = await page.GotoAsync(health);
        if (response is null || response.Request.RedirectedFrom is not null || response.Url != health || page.Url != health ||
            response.Status != (int)System.Net.HttpStatusCode.OK || await response.TextAsync() != Healthy ||
            (await page.Context.CookiesAsync()).Count != 0)
        {
            throw new InvalidOperationException(NotReady);
        }
    }

    /// <summary>Arms the existing navigation budget before one click; observes both tasks and retains an action failure as primary.</summary>
    internal static Task SubmitAsync(IPage page, ILocator submit, string destination) =>
        SubmitAsync(page, submit, value => string.Equals(value, destination, StringComparison.Ordinal));

    /// <summary>Waits for the designated terminal document under the same single action and navigation deadlines.</summary>
    internal static async Task SubmitAsync(IPage page, ILocator submit, Func<string, bool> terminal)
    {
        var navigation = page.WaitForURLAsync(terminal,
            new()
            {
                Timeout = NavigationTimeoutMilliseconds
            });
        ExceptionDispatchInfo? actionFailure = null;
        try
        {
            var action = new LocatorClickOptions { Timeout = ActionTimeoutMilliseconds };
#pragma warning disable CS0612 // Pinned Playwright 1.63 still defaults false; its deprecation announces a future true default. Navigation is explicitly awaited above.
            action.NoWaitAfter = true;
#pragma warning restore CS0612
            await submit.ClickAsync(action);
        }
        catch (Exception error)
        {
            actionFailure = ExceptionDispatchInfo.Capture(error);
        }
        try
        {
            await navigation;
        }
        catch when (actionFailure is not null) { }
        actionFailure?.Throw();
    }
}
