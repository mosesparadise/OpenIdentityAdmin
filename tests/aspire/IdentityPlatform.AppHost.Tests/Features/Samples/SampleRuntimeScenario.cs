using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features.Samples;

/// <summary>Owns a full ordinary Aspire sample walkthrough and fresh disposable run for each retained provider/browser cell.</summary>
internal static class SampleRuntimeScenario
{
    private const int DeadlineMinutes = 9;
    private const string Startup = "sample process readiness";
    private const string Browser = "sample browser creation";
    private const string Navigation = "sample waiting-page navigation";
    private const string WaitingPage = "sample waiting-page assertion";
    private const string Setup = "administrator catalogue and protected sample setup";
    private const string CancelAuthentication = "sample password, MFA and cancelled consent";
    private const string AllowAuthentication = "sample password, MFA and allowed consent";
    private const string Resource = "sample profile and API";
    private const string Isolation = "sample browser isolation";
    private const string Probe = "fresh sample HTTPS readiness before cookie restoration";
    private const string Replay = "fresh sample home after cookie restoration";
    private const string Health = SampleBrowserJourney.Address + "health", Healthy = "Healthy";
    private const string MissingSession = "The previous sample session was not restored.";
    private const string NotReady = "Fresh sample browser readiness failed.";
    private const string Restart = "fresh disposable sample run";
    private const string Waiting = "Configure this sample";
    private const string SignedIn = "Signed in as";
    private const string FailurePrefix = "Sample runtime verification failed during ";
    private const string FailureSuffix = ". Private browser, credential and protocol output was not retained.";

    /// <summary>Executes UI-created policy and dashboard stdin before native client/resource calls; existing administrator journeys remain separate.</summary>
    internal static async Task RunAsync(string provider, string engine)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(DeadlineMinutes));
        var phase = Startup;
        try
        {
            var cookies = await JourneyAsync(provider, engine, value => phase = value, deadline.Token);
            phase = Restart;
            await using var fresh = await LocalDemoRuntime.StartAsync(provider, deadline.Token);
            await fresh.WaitForSamplesAsync(deadline.Token);
            await using var replay = await LocalDemoBrowser.CreateAsync(engine);
            phase = Probe;
            await RequireFreshOriginAsync(replay.Page);
            phase = Replay;
            await replay.RestoreAsync(cookies);
            await RequireRestoredAsync(replay.Context, cookies);
            await SampleConsentNavigation.OpenHomeAsync(replay.Page);
            await replay.Page.GetByText(Waiting, new()
            {
                Exact = true
            }).WaitForAsync();
            Assert.Equal(0, await replay.Page.GetByText(SignedIn, new()
            {
                Exact = false
            }).CountAsync());
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(FailurePrefix + phase + FailureSuffix + LocalDemoFailureEvidence.Describe(error));
        }
    }

    /// <summary>Check canonical browser TLS and the new listener once, before introducing credentials from the previous run.</summary>
    internal static async Task RequireFreshOriginAsync(IPage page)
    {
        if ((await page.Context.CookiesAsync()).Count != 0)
        {
            throw new InvalidOperationException(NotReady);
        }
        var response = await page.GotoAsync(Health);
        if (response is null || response.Request.RedirectedFrom is not null || response.Url != Health || page.Url != Health ||
            response.Status != (int)System.Net.HttpStatusCode.OK || await response.TextAsync() != Healthy ||
            (await page.Context.CookiesAsync()).Count != 0)
        {
            throw new InvalidOperationException(NotReady);
        }
    }

    /// <summary>Check the old sample session in memory. A discarded cookie cannot prove invalidation on restart.</summary>
    internal static async Task RequireRestoredAsync(IBrowserContext context, Cookie[] cookies)
    {
        var original = cookies.SingleOrDefault(cookie => cookie.Name == SampleBrowserJourney.SampleCookie);
        var restored = (await context.CookiesAsync(SampleBrowserJourney.Address))
            .SingleOrDefault(cookie => cookie.Name == SampleBrowserJourney.SampleCookie);
        if (string.IsNullOrEmpty(original?.Value) || restored is not { Secure: true, HttpOnly: true } || restored.Value != original.Value)
        {
            throw new InvalidOperationException(MissingSession);
        }
    }

    /// <summary>Retains only real protected cookies in memory for restart verification after all resources dispose normally.</summary>
    private static async Task<Cookie[]> JourneyAsync(string provider, string engine, Action<string> phase, CancellationToken token)
    {
        await using var runtime = await LocalDemoRuntime.StartAsync(provider, token);
        await runtime.WaitForSamplesAsync(token);
        phase(Browser);
        await using var browser = await LocalDemoBrowser.CreateAsync(engine);
        phase(Navigation);
        await SampleConsentNavigation.OpenHomeAsync(browser.Page);
        phase(WaitingPage);
        await browser.Page.GetByText(Waiting, new()
        {
            Exact = true
        }).WaitForAsync();
        phase(Setup);
        await runtime.InitializeAsync(token);
        await browser.EnrollAsync(runtime);
        await browser.SignInAsync(runtime);
        var registration = await SampleCatalogueJourney.CreateAsync(browser.Page);
        await runtime.ConfigureSampleAsync(registration.ClientId, registration.Secret, token);
        phase(CancelAuthentication);
        await SampleBrowserJourney.SignInAsync(browser.Page, runtime, browser, allow: false, token);
        phase(AllowAuthentication);
        await SampleBrowserJourney.SignInAsync(browser.Page, runtime, browser, allow: true, token);
        phase(Resource);
        await SampleBrowserJourney.ResourcesAsync(browser.Page, registration.Secrets);
        phase(Isolation);
        await using var independent = await browser.Context.Browser!.NewContextAsync();
        LocalDemoNavigation.Configure(independent);
        var second = await independent.NewPageAsync();
        await SampleBrowserJourney.SignInAsync(second, runtime, browser, allow: true, token);
        await SampleBrowserJourney.LogoutAsync(browser.Page);
        await SampleBrowserJourney.ResourcesAsync(second, registration.Secrets);
        await SampleCatalogueJourney.RemoveEmailAsync(browser.Page, registration.ClientId);
        await SampleBrowserJourney.ChangedPolicyAsync(second);
        return await CookiesAsync(independent);
    }

    /// <summary>Copies actual protected browser cookies in memory for replay only after the original disposable graph closes.</summary>
    private static async Task<Cookie[]> CookiesAsync(IBrowserContext context) =>
        (await context.CookiesAsync()).Select(cookie => new Cookie
        {
            Name = cookie.Name,
            Value = cookie.Value,
            Domain = cookie.Domain,
            Path = cookie.Path,
            HttpOnly = cookie.HttpOnly,
            Secure = cookie.Secure,
            SameSite = cookie.SameSite,
            Expires = cookie.Expires
        }).ToArray();
}
