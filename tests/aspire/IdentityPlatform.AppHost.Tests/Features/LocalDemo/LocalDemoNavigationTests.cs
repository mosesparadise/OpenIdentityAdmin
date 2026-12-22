using System.Diagnostics;
using System.Net;
using IdentityPlatform.AppHost.Tests.Features.Samples;
using CallbackFields = IdentityPlatform.AppHost.Tests.Features.Samples.SampleConsentNavigation.CallbackFields;

namespace IdentityPlatform.AppHost.Tests.Features.LocalDemo;

/// <summary>Requires actual browser before/after and failure controls in each existing browser-provisioned LocalDemo provider lane.</summary>
public sealed class LocalDemoNavigationTests
{
    private const string ActionDeadline = "Timeout 15000ms exceeded";
    private const string NavigationDeadline = "Timeout 20000ms exceeded";
    private const string AbandonedNavigation = "The pending navigation waiter was abandoned after the action failed.";
    private const int DelayedActionMilliseconds = 7000;
    private const string DelayAction = "(button, delay) => { button.disabled = true; setTimeout(() => button.disabled = false, delay); }";
    private const string PostgreSql = "PostgreSql";
    private const string SqlServer = "SqlServer";
    private static readonly TimeSpan JoinedNavigationLowerBound = TimeSpan.FromSeconds(19);

    /// <summary>The original click aborts a permitted navigation; the shared demo helper completes the same chain with one POST in a fresh context.</summary>
    [Theory]
    [InlineData(PostgreSql, Traits = ["Provider", PostgreSql])]
    [InlineData(SqlServer, Traits = ["Provider", SqlServer])]
    public async Task Given_RedirectChainBeyondActionBudget_When_SubmittedWithOwnedNavigation_Then_ExactDestinationCompletesWithoutResubmission(string provider)
    {
        Assert.Contains(provider, new[] { PostgreSql, SqlServer });
        await using var fixture = await LocalDemoNavigationFixture.CreateAsync();
        await using (var original = await fixture.ContextAsync())
        {
            var page = await original.NewPageAsync();
            await fixture.OpenAsync(page, LocalDemoNavigationFixture.FormPath);
            var error = await Assert.ThrowsAsync<TimeoutException>(() => page.Locator(LocalDemoNavigationFixture.SubmitSelector).ClickAsync());
            Assert.Contains(ActionDeadline, error.Message, StringComparison.Ordinal);
            Assert.Equal(1, fixture.Submissions);
        }
        await using var corrected = await fixture.ContextAsync();
        var current = await corrected.NewPageAsync();
        await fixture.OpenAsync(current, LocalDemoNavigationFixture.FormPath);
        await LocalDemoNavigation.SubmitAsync(current, current.Locator(LocalDemoNavigationFixture.SubmitSelector), fixture.Destination);
        Assert.Equal(fixture.Destination, current.Url);
        Assert.True(await current.Locator(LocalDemoNavigationFixture.CompleteSelector).IsVisibleAsync());
        Assert.Equal(2, fixture.Submissions);
    }

    /// <summary>Retains actionability, caps unfinished navigation and proves delayed action cannot restart the already-armed navigation budget.</summary>
    [Theory]
    [InlineData(PostgreSql, Traits = ["Provider", PostgreSql])]
    [InlineData(SqlServer, Traits = ["Provider", SqlServer])]
    public async Task Given_UnavailableActionOrUnfinishedNavigation_When_SubmittedOnce_Then_OriginalDeadlinesDenyAndBothWaitersAreObserved(string provider)
    {
        Assert.Contains(provider, new[] { PostgreSql, SqlServer });
        await using var fixture = await LocalDemoNavigationFixture.CreateAsync();
        await RequireUnavailableActionAsync(fixture);
        await RequireFreshOriginAsync(fixture);
        await RequireTerminalCallbackAsync(fixture);
        await using (var hanging = await fixture.ContextAsync())
        {
            var current = await hanging.NewPageAsync();
            await fixture.OpenAsync(current, LocalDemoNavigationFixture.HangingPath);
            await RequireNavigationTimeoutAsync(fixture, current);
            Assert.Equal(1, fixture.Submissions);
        }
        await using var delayed = await fixture.ContextAsync();
        var action = await delayed.NewPageAsync();
        await fixture.OpenAsync(action, LocalDemoNavigationFixture.FormPath);
        await action.Locator(LocalDemoNavigationFixture.SubmitSelector).EvaluateAsync(DelayAction, DelayedActionMilliseconds);
        await RequireNavigationTimeoutAsync(fixture, action);
        Assert.Equal(2, fixture.Submissions);
    }

    /// <summary>Proves action denial sends nothing and its primary error survives joining the outstanding navigation waiter.</summary>
    private static async Task RequireUnavailableActionAsync(LocalDemoNavigationFixture fixture)
    {
        await using var disabled = await fixture.ContextAsync();
        var page = await disabled.NewPageAsync();
        await fixture.OpenAsync(page, LocalDemoNavigationFixture.DisabledPath);
        var elapsed = Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<TimeoutException>(() => SampleConsentNavigation.SubmitAsync(page,
            page.Locator(LocalDemoNavigationFixture.SubmitSelector), fixture.Destination));
        Assert.Contains(ActionDeadline, error.Message, StringComparison.Ordinal);
        RequireSafeFailureEvidence(error);
        const string NoNavigation = "requested=None, failed=None, page=Other, consent=0, authorize=0, callback=0, home=0, parsed=False, loaded=False, callbackFields=None.";
        Assert.EndsWith(NoNavigation, LocalDemoFailureEvidence.Describe(error), StringComparison.Ordinal);
        Assert.True(elapsed.Elapsed >= JoinedNavigationLowerBound, AbandonedNavigation);
        Assert.Equal(0, fixture.Submissions);
    }

    /// <summary>A healthy response must precede cookie restoration. An HTTP failure or wrong body fails immediately without retry.</summary>
    private static async Task RequireFreshOriginAsync(LocalDemoNavigationFixture fixture)
    {
        const int rejected = 2, total = 3;
        const string health = SampleBrowserJourney.Address + "health", healthy = "Healthy", invalid = "Unavailable";
        await using var context = await fixture.ContextAsync();
        var page = await context.NewPageAsync();
        var requests = 0;
        var status = HttpStatusCode.ServiceUnavailable;
        var body = healthy;
        await page.RouteAsync(health, async route =>
        {
            requests++;
            await route.FulfillAsync(new()
            {
                Status = (int)status,
                Body = body
            });
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => LocalDemoNavigation.RequireFreshOriginAsync(page, health));
        Assert.Equal(1, requests);
        status = HttpStatusCode.OK;
        body = invalid;
        await Assert.ThrowsAsync<InvalidOperationException>(() => LocalDemoNavigation.RequireFreshOriginAsync(page, health));
        Assert.Equal(rejected, requests);
        body = healthy;
        await LocalDemoNavigation.RequireFreshOriginAsync(page, health);
        Assert.Equal(total, requests);
        await RequireRestorationAsync(context, page, health);
        await RequireAdministratorPairAsync(context);
        Assert.Equal(total, requests);
    }

    /// <summary>Reject missing replay state and reject a probe attempted after session restoration without sending a request.</summary>
    private static async Task RequireRestorationAsync(Microsoft.Playwright.IBrowserContext context, Microsoft.Playwright.IPage page, string health)
    {
        const string value = "synthetic-sample-session";
        var cookie = new Microsoft.Playwright.Cookie
        {
            Name = SampleBrowserJourney.SampleCookie,
            Url = SampleBrowserJourney.Address,
            Value = value,
            Secure = true,
            HttpOnly = true
        };
        await Assert.ThrowsAsync<InvalidOperationException>(() => SampleRuntimeScenario.RequireRestoredAsync(context, [cookie]));
        await context.AddCookiesAsync([cookie]);
        await SampleRuntimeScenario.RequireRestoredAsync(context, [cookie]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => LocalDemoNavigation.RequireFreshOriginAsync(page, health));
    }

    /// <summary>Rejects partial and mismatched authority without navigating with credentials or exposing their values.</summary>
    private static async Task RequireAdministratorPairAsync(Microsoft.Playwright.IBrowserContext context)
    {
        const string Session = "__Host-identity-admin-session", Generation = "__Host-identity-admin-generation";
        const string Original = "synthetic-original", Changed = "synthetic-changed";
        Microsoft.Playwright.Cookie[] pair = [AdministratorCookie(Session, Original), AdministratorCookie(Generation, Original)];
        await context.ClearCookiesAsync();
        await context.AddCookiesAsync([pair[0]]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => LocalDemoRuntimeTests.RequireRestoredAsync(context, pair));
        await context.AddCookiesAsync([AdministratorCookie(Generation, Changed)]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => LocalDemoRuntimeTests.RequireRestoredAsync(context, pair));
        await context.AddCookiesAsync(pair);
        await LocalDemoRuntimeTests.RequireRestoredAsync(context, pair);
    }

    /// <summary>Constructs only synthetic host-scoped authority for the in-memory restoration controls.</summary>
    private static Microsoft.Playwright.Cookie AdministratorCookie(string name, string value)
    {
        const string Root = "/";
        return new()
        {
            Name = name,
            Domain = new Uri(LocalDemoBrowser.StatusUrl).Host,
            Path = Root,
            Value = value,
            Secure = true,
            HttpOnly = true
        };
    }

    /// <summary>Requires a failed callback document to end the one-click journey with its status and safe parameter shape.</summary>
    private static async Task RequireTerminalCallbackAsync(LocalDemoNavigationFixture fixture)
    {
        const string Callback = "https://sample.dev.localhost:17446/callback";
        const string Canary = "synthetic-callback-value";
        const string Submit = "button";
        const string ErrorDocument = "<p>Sign-in ended</p>";
        const string Html = "text/html";
        const string Form = "<form action='" + Callback + "'><input name='error' value='" + Canary +
            "'><input name='state' value='" + Canary + "'><button>Continue</button></form>";
        const string QueryGlob = "?*";
        const string Expected = "callback=400, home=0, parsed=False, loaded=False, callbackFields=Error, State.";
        await using var context = await fixture.ContextAsync();
        var page = await context.NewPageAsync();
        var requests = 0;
        await page.RouteAsync(Callback + QueryGlob, async route =>
        {
            requests++;
            await route.FulfillAsync(new()
            {
                Status = (int)HttpStatusCode.BadRequest,
                ContentType = Html,
                Body = ErrorDocument
            });
        });
        await page.SetContentAsync(Form);
        var error = await Assert.ThrowsAsync<Xunit.Sdk.TrueException>(() =>
            SampleConsentNavigation.SubmitAsync(page, page.Locator(Submit), SampleBrowserJourney.Address));
        Assert.Equal(1, requests);
        var evidence = LocalDemoFailureEvidence.Describe(error);
        Assert.EndsWith(Expected, evidence, StringComparison.Ordinal);
        Assert.DoesNotContain(Canary, evidence, StringComparison.Ordinal);
        await RequireHomeResponseAsync(page);
    }

    /// <summary>A terminal home document with an unsuccessful HTTP status stays a failure, even when it contains recognizable markup.</summary>
    private static async Task RequireHomeResponseAsync(Microsoft.Playwright.IPage page)
    {
        const string Html = "text/html", Body = "<p>Configure this sample</p>", Status = "home=503";
        var requests = 0;
        await page.RouteAsync(SampleBrowserJourney.Address, async route =>
        {
            requests++;
            await route.FulfillAsync(new()
            {
                Status = (int)HttpStatusCode.ServiceUnavailable,
                ContentType = Html,
                Body = Body
            });
        });
        var error = await Assert.ThrowsAsync<Xunit.Sdk.EqualException>(() => SampleConsentNavigation.OpenHomeAsync(page));
        Assert.Equal(1, requests);
        Assert.Contains(Status, LocalDemoFailureEvidence.Describe(error), StringComparison.Ordinal);
    }

    /// <summary>Requires the original twenty-second native navigation failure instead of accepting click completion or resetting the wait.</summary>
    private static async Task RequireNavigationTimeoutAsync(LocalDemoNavigationFixture fixture, Microsoft.Playwright.IPage page)
    {
        var error = await Assert.ThrowsAsync<TimeoutException>(() => LocalDemoNavigation.SubmitAsync(page,
            page.Locator(LocalDemoNavigationFixture.SubmitSelector), fixture.Destination));
        Assert.Contains(NavigationDeadline, error.Message, StringComparison.Ordinal);
        RequireSafeFailureEvidence(error);
    }

    /// <summary>Actual native timeouts keep a fixed category while nested secret-bearing errors cannot enter the diagnostic surface.</summary>
    private static void RequireSafeFailureEvidence(Exception error)
    {
        const string TimeoutCategory = " Failure category=Timeout; sources=";
        const string Canary = "synthetic-private-demo-canary";
        const string Private = "https://example.invalid/?code=synthetic-private-demo-canary <input value='synthetic-private-demo-canary'>";
        const string DataKey = "private-detail";
        Assert.StartsWith(TimeoutCategory, LocalDemoFailureEvidence.Describe(error), StringComparison.Ordinal);
        RequireNavigationLocation(LocalDemoFailureEvidence.Describe(error));
        Exception[] controls = [new Microsoft.Playwright.PlaywrightException(Private), new Xunit.Sdk.XunitException(Private),
            new AggregateException(error, new InvalidOperationException(Private, new TimeoutException(Private)))];
        foreach (var control in controls)
        {
            control.Data[DataKey] = Canary;
            var result = LocalDemoFailureEvidence.Describe(control);
            Assert.DoesNotContain(Canary, result, StringComparison.Ordinal);
            Assert.DoesNotContain(Private, result, StringComparison.Ordinal);
            Assert.DoesNotContain(DataKey, result, StringComparison.Ordinal);
            if (control is AggregateException)
            {
                RequireNavigationLocation(result);
            }
        }
        RequireClosedBrowserFailure();
        const string Callback = "https://sample.dev.localhost:17446/callback";
        const string Consent = "https://issuer.dev.localhost:17443/account/application/sign-in";
        const string Query = "?private=synthetic-private-demo-canary#fragment";
        const string SuccessFields = "?code=x&state=y";
        const string AmbiguousFields = "?code=x&error=y&%63ode=z";
        Assert.Equal(CallbackFields.None, SampleConsentNavigation.ReadCallbackFields(Callback + Query));
        Assert.Equal(CallbackFields.Code | CallbackFields.State, SampleConsentNavigation.ReadCallbackFields(Callback + SuccessFields));
        Assert.Equal(CallbackFields.Code | CallbackFields.Error | CallbackFields.Repeated,
            SampleConsentNavigation.ReadCallbackFields(Callback + AmbiguousFields));
        Assert.Equal(SampleConsentNavigation.Route.Callback, SampleConsentNavigation.Classify(Callback + Query));
        Assert.Equal(SampleConsentNavigation.Route.Consent, SampleConsentNavigation.Classify(Consent + Query));
        Assert.Equal(SampleConsentNavigation.Route.Other, SampleConsentNavigation.Classify(Private));
        Assert.Equal(SampleConsentNavigation.Route.Other, SampleConsentNavigation.Classify(Callback + Canary));
    }

    /// <summary>Known native error identifiers remain finite; private suffixes, unknown codes, ambiguity and nonbrowser text never escape.</summary>
    private static void RequireClosedBrowserFailure()
    {
        const string Private = "https://example.invalid/?code=synthetic-private-demo-canary";
        const string Network = "net::ERR_CONNECTION_RESET";
        const string OtherNetwork = "net::ERR_EMPTY_RESPONSE";
        const string UnknownNetwork = "net::ERR_SYNTHETIC_PRIVATE";
        const string Expected = "browser=ERR_CONNECTION_RESET.";
        const string Unknown = "browser=Unknown.";
        const string NotBrowser = "browser=NotBrowser.";
        const string At = " at ";
        const string Extension = "_PRIVATE";
        var known = LocalDemoFailureEvidence.Describe(new Microsoft.Playwright.PlaywrightException(Network + At + Private));
        Assert.EndsWith(Expected, known, StringComparison.Ordinal);
        Assert.DoesNotContain(Private, known, StringComparison.Ordinal);
        Assert.EndsWith(Expected, LocalDemoFailureEvidence.Describe(new Microsoft.Playwright.PlaywrightException(Network)), StringComparison.Ordinal);
        Assert.EndsWith(Unknown, LocalDemoFailureEvidence.Describe(new Microsoft.Playwright.PlaywrightException(Network + Extension)), StringComparison.Ordinal);
        Assert.EndsWith(Unknown, LocalDemoFailureEvidence.Describe(new Microsoft.Playwright.PlaywrightException(UnknownNetwork + Private)), StringComparison.Ordinal);
        Assert.EndsWith(Unknown, LocalDemoFailureEvidence.Describe(new Microsoft.Playwright.PlaywrightException(Network + At + OtherNetwork)), StringComparison.Ordinal);
        Assert.EndsWith(NotBrowser, LocalDemoFailureEvidence.Describe(new InvalidOperationException(Network + Private)), StringComparison.Ordinal);
    }

    /// <summary>Rejects a sanitizer that suppresses every source location instead of retaining the actual owned-navigation failure.</summary>
    private static void RequireNavigationLocation(string diagnostic)
    {
        const string Pattern = @"LocalDemoNavigation\.cs:([0-9]+)";
        const int MaximumLine = 100000;
        var match = System.Text.RegularExpressions.Regex.Match(diagnostic, Pattern);
        Assert.True(match.Success);
        Assert.True(int.TryParse(match.Groups[1].Value, out var line));
        Assert.InRange(line, 1, MaximumLine);
    }
}
