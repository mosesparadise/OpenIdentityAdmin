using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features.LocalDemo;

/// <summary>Requires the real container graph, stdin provisioning, trusted browser TLS and disposable restart on each provider.</summary>
public sealed class LocalDemoRuntimeTests
{
    private const string StartupPhase = "container startup";
    private const string InitializationPhase = "stdin initialization";
    private const string EnrollmentPhase = "password and TOTP enrollment";
    private const string LoginPhase = "fresh browser login";
    private const string UserDirectoryPhase = "user directory search and profile creation and editing";
    private const string DocumentationPhase = "protected contracts and viewers";
    private const string ApplicationsPhase = "application list and editor journeys";
    private const string LocalLogoutPhase = "local logout and replay denial";
    private const string SecondLoginPhase = "fresh second ceremony";
    private const string FinalLoginPhase = "fresh post-logout ceremony";
    private const string IssuerPositivePhase = "issuer cookie positive control";
    private const string IssuerLogoutPhase = "issuer logout confirmation and return";
    private const string IssuerDeniedPhase = "old issuer cookie denial";
    private const string LiveReplayPhase = "live session replay on the original run";
    private const string DisposalPhase = "owned graph disposal";
    private const string ReadinessPhase = "fresh administrator HTTPS readiness without cookies";
    private const string ReplayPhase = "restored administrator session invalidation";
    private const string RestartPhase = "new disposable run invalidation";
    private const string FailurePrefix = "Local demo verification failed during ";
    private const string FailureSuffix = ". No private browser or process output is retained.";
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(9);

    /// <summary>Normal runtime hosts perform genuine enrollment/fresh login/both logout paths and reject authentic cookies after a new run.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_DisposableContainerDemo_When_RealBrowserJourneysAndRestartRun_Then_AuthorityAndLifecycleRemainBounded(string provider)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(Deadline);
        var phase = StartupPhase;
        try
        {
            var cookies = await CompleteJourneysAsync(provider, value => phase = value, deadline.Token);
            phase = RestartPhase;
            await using var fresh = await LocalDemoRuntime.StartAsync(provider, deadline.Token);
            // Launch Chromium only after the last sample containers have joined the new network.
            await fresh.WaitForSamplesAsync(deadline.Token);
            await using var replay = await LocalDemoBrowser.CreateAsync();
            phase = ReadinessPhase;
            await LocalDemoNavigation.RequireFreshOriginAsync(replay.Page, LocalDemoBrowser.HealthUrl);
            phase = ReplayPhase;
            await replay.RestoreAsync(cookies);
            await RequireRestoredAsync(replay.Context, cookies);
            await replay.RequireStatusAsync(false);
        }
        catch (Exception error)
        {
            // Native browser exceptions may contain private form values or protocol URLs.
            var diagnostic = error is LocalDemoSignInFailure observed ? observed.Message : LocalDemoFailureEvidence.Describe(error);
            throw new InvalidOperationException(FailurePrefix + phase + FailureSuffix + diagnostic);
        }
    }

    /// <summary>Rejects anonymous replay caused by a missing or replaced session or generation cookie before the single status request.</summary>
    internal static async Task RequireRestoredAsync(IBrowserContext context, Cookie[] cookies)
    {
        const string Session = "__Host-identity-admin-session";
        const string Generation = "__Host-identity-admin-generation";
        const string Missing = "The previous administrator session was not restored.";
        var active = await context.CookiesAsync(LocalDemoBrowser.StatusUrl);
        foreach (var name in new[] { Session, Generation })
        {
            var original = cookies.SingleOrDefault(cookie => cookie.Name == name);
            var restored = active.SingleOrDefault(cookie => cookie.Name == name);
            if (string.IsNullOrEmpty(original?.Value) || restored is not { Secure: true, HttpOnly: true } || restored.Value != original.Value)
            {
                throw new InvalidOperationException(Missing);
            }
        }
    }

    /// <summary>Proves independent issuer revocation and retains a genuinely live final session for the new-run invalidation control.</summary>
    private static async Task<Cookie[]> CompleteJourneysAsync(string provider, Action<string> phase, CancellationToken token)
    {
        await using var runtime = await LocalDemoRuntime.StartAsync(provider, token);
        await runtime.WaitForSamplesAsync(token);
        await using var browser = await LocalDemoBrowser.CreateAsync();
        phase(InitializationPhase);
        await runtime.InitializeAsync(token);
        phase(EnrollmentPhase);
        await browser.EnrollAsync(runtime);
        phase(LoginPhase);
        await browser.SignInAsync(runtime);
        phase(UserDirectoryPhase);
        await LocalDemoUserDirectory.RequireAsync(browser.Page, token);
        phase(DocumentationPhase);
        await LocalDemoDocumentation.RequireAsync(browser.Page, token);
        phase(ApplicationsPhase);
        await browser.RequireApplicationsAsync(runtime, phase);
        var cookies = await browser.CookiesAsync();
        phase(LocalLogoutPhase);
        await browser.LogoutAsync(issuer: false);
        await browser.RequireClientReplayAsync(cookies, authenticated: false);
        phase(SecondLoginPhase);
        await browser.SignInAsync(runtime);
        cookies = await browser.CookiesAsync();
        phase(IssuerPositivePhase);
        await browser.RequireIssuerReplayAsync(cookies, true);
        phase(IssuerLogoutPhase);
        await browser.LogoutAsync(issuer: true);
        phase(IssuerDeniedPhase);
        await browser.RequireIssuerReplayAsync(cookies, false);
        phase(FinalLoginPhase);
        await browser.SignInAsync(runtime);
        await browser.RequireStatusAsync(true);
        var live = await browser.CookiesAsync();
        phase(LiveReplayPhase);
        await browser.RequireClientReplayAsync(live, authenticated: true);
        phase(DisposalPhase);
        return live;
    }

}
