using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Browser;
using IdentityPlatform.Administrator.Tests.Fixtures;
using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features;

/// <summary>Exercises normal demo pages over real browser TLS without authority fixtures, certificate overrides or screenshots.</summary>
internal sealed class LocalDemoBrowser : IAsyncDisposable
{
    private const string DocumentationLinks = "nav a[href^='/docs/']";
    private const string ChromiumEngine = "chromium";
    private const string WebKitEngine = "webkit";
    private const string UnsupportedEngine = "Unsupported retained browser.";
    internal IPage Page => page;
    internal IBrowserContext Context => context;
    private const string ApplicationsPhase = "protected application list";
    private const string RelyingPartyPhase = "managed test-client HTTPS startup";
    private const string EditorPhase = "application creation, edit and replacement";
    private const string SubjectPhase = "current managed subject binding";
    private const string ManagedPhase = "managed password, MFA, consent and client callback";
    private const string GrantPhase = "explicit grant confirmation and Worker completion";
    private const string WorkspacePath = "/";
    private const string ReadSubject = "async () => { const r=await fetch('/bff/session',{cache:'no-store'}); if(r.status!==200)throw new Error('Session unavailable'); const body=await r.json(); if(!body.authenticated || typeof body.subject!=='string')throw new Error('Session unavailable'); return body.subject; }";
    private const string WorkspaceSignedOut = "Not signed in";
    private const string WorkspaceSignedIn = "You’re signed in";
    private const string WorkspaceSignIn = "Sign in";
    private const string WorkspaceView = "View session";
    private const string WorkspaceIdentity = ".account-id";
    private const string WorkspaceReturn = "#workspace-return";

    private const int SuccessStatus = 200;
    private const int UnauthorizedStatus = 401;
    private const string SecurityPath = "/account/administrator/security";
    private const int RecoveryCodeCount = 10;
    private const string EnrollmentPath = "/account/administrator/enrollment";
    private const string SetupKey = "#setup-key";
    private const string RecoveryCodes = ".recovery-codes code";
    private const string StartLabel = "Start sign-in";
    internal const string StatusUrl = Client + "/bff/session";
    internal const string HealthUrl = Client + "/health";
    private const string AuthenticatedField = "authenticated";
    private const string LogoutPath = "/bff/logout";
    private const string IssuerChoice = "button[name=Mode][value=issuer]";
    private const string LocalChoice = "button[name=Mode][value=local]";
    private const string Main = "main";
    private const string LocalSuccess = "session has ended locally";
    private const string IssuerLink = "#issuer-sign-out";
    private const string ConfirmIssuer = "Sign out this issuer session";
    private const string Unverified = "Issuer sign-out result is unverified.";
    private const string Issuer = "https://issuer.dev.localhost:17443";
    private const string Client = "https://bff.dev.localhost:17444";
    private const string UsernameField = "#username";
    private const string PasswordField = "#password";
    private const string Submit = "#submit";
    private const string CodeField = "#code";
    private readonly IPlaywright playwright;
    private readonly IBrowser browser;
    private readonly IBrowserContext context;
    private readonly IPage page;
    private readonly HashSet<string> usedCodes = new(StringComparer.Ordinal);
    private string? seed;

    /// <summary>Exercises the actual API-backed list through the shipped React view without exposing its protected transport.</summary>
    internal async Task RequireApplicationsAsync(LocalDemoRuntime runtime, Action<string> phase)
    {
        phase(ApplicationsPhase);
        await LocalDemoApplications.RequireAsync(page);
        phase(RelyingPartyPhase);
        await using var relyingParty = new ManagedBrowserRelyingParty();
        await relyingParty.StartAsync(new Uri(Issuer));
        phase(EditorPhase);
        var registration = await ApplicationEditorJourney.RunAsync(page, new Uri(Client), new Uri(Issuer), DateTimeOffset.UtcNow, callback: relyingParty.Callback);
        phase(SubjectPhase);
        var subject = await page.EvaluateAsync<string>(ReadSubject);
        phase(ManagedPhase);
        await ManagedBrowserJourney.RunAsync(page, relyingParty, registration, LocalDemoRuntime.Username, runtime.Password,
            ManagedFactorAsync, subject);
        await ApplicationStateJourney.ChangeAsync(page, new Uri(Client), registration, enabled: false);
        await ApplicationStateJourney.RequireDeniedAsync(page, new Uri(Issuer), registration);
        phase(GrantPhase);
        await ApplicationGrantJourney.RunAsync(page, new Uri(Client), registration);
        await ApplicationStateJourney.ChangeAsync(page, new Uri(Client), registration, enabled: true);
        phase(ManagedPhase);
        await ManagedBrowserJourney.RunAsync(page, relyingParty, registration, LocalDemoRuntime.Username, runtime.Password,
            ManagedFactorAsync, subject);
    }

    /// <summary>Uses the same real enrollment seed and replay set for the additional managed-client MFA ceremony.</summary>
    private Task<string> ManagedFactorAsync()
    {
        var code = FactorOracle.UnusedCode(seed!, usedCodes);
        usedCodes.Add(code);
        return Task.FromResult(code);
    }

    /// <summary>Reserves time for one real counter rollover before the sample starts its native sign-in ceremony.</summary>
    internal Task PrepareSampleFactorAsync(CancellationToken token) =>
        FactorOracle.PrepareUnusedCodeAsync(seed!, usedCodes, token, validAfterRollover: true);

    /// <summary>Selects an unused code at the form that remains valid across the next native counter transition.</summary>
    internal string SelectSampleFactor()
    {
        var code = FactorOracle.AvailableCode(seed!, usedCodes, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), validAfterRollover: true);
        Assert.NotNull(code);
        usedCodes.Add(code);
        return code;
    }

    /// <summary>Retains sensitive browser state only in memory until the context closes.</summary>
    private LocalDemoBrowser(IPlaywright playwright, IBrowser browser, IBrowserContext context, IPage page)
    {
        this.playwright = playwright;
        this.browser = browser;
        this.context = context;
        this.page = page;
    }

    /// <summary>Launches Chromium with ordinary certificate validation, the engine available to the Windows demo audience.</summary>
    internal static async Task<LocalDemoBrowser> CreateAsync(string engine = ChromiumEngine)
    {
        var playwright = await Playwright.CreateAsync();
        IBrowser? browser = null;
        try
        {
            browser = await (engine switch
            {
                ChromiumEngine => playwright.Chromium,
                WebKitEngine => playwright.Webkit,
                _ => throw new InvalidOperationException(UnsupportedEngine)
            }).LaunchAsync();
            var context = await browser.NewContextAsync();
            LocalDemoNavigation.Configure(context);
            return new(playwright, browser, context, await context.NewPageAsync());
        }
        catch
        {
            if (browser is not null)
            {
                await browser.DisposeAsync();
            }
            playwright.Dispose();
            throw;
        }
    }

    /// <summary>Uses the pending bootstrap account and a real independently computed TOTP, then observes one-time recovery output.</summary>
    internal async Task EnrollAsync(LocalDemoRuntime runtime)
    {
        var response = await page.GotoAsync(Issuer + EnrollmentPath);
        Assert.Equal(SuccessStatus, response!.Status);
        await CredentialsAsync(runtime);
        await page.Locator(SetupKey).WaitForAsync();
        seed = await page.Locator(SetupKey).InputValueAsync();
        var code = FactorOracle.Code(seed, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        usedCodes.Add(code);
        await page.Locator(CodeField).FillAsync(code);
        await page.Locator(Submit).ClickAsync();
        await page.Locator(RecoveryCodes).First.WaitForAsync();
        Assert.Equal(RecoveryCodeCount, await page.Locator(RecoveryCodes).CountAsync());
    }

    /// <summary>Every explicit login must render a new password and MFA form, including when an issuer cookie already exists.</summary>
    internal async Task SignInAsync(LocalDemoRuntime runtime)
    {
        await FactorOracle.PrepareUnusedCodeAsync(seed!, usedCodes, TestContext.Current.CancellationToken);
        var evidence = new LocalDemoSignInEvidence();
        page.Response += evidence.Observe;
        try
        {
            await SignInAsync(runtime, evidence);
        }
        finally { page.Response -= evidence.Observe; }
    }

    /// <summary>Records finite failure observations while the exact post-MFA navigation owns its already-configured twenty-second budget.</summary>
    private async Task SignInAsync(LocalDemoRuntime runtime, LocalDemoSignInEvidence evidence)
    {
        string? code = null;
        long sampled = 0;
        try
        {
            evidence.Current = LocalDemoSignInEvidence.Stage.Navigation;
            await OpenWorkspaceSignInAsync();
            evidence.Current = LocalDemoSignInEvidence.Stage.Start;
            await page.GetByRole(AriaRole.Button, new()
            {
                Name = StartLabel,
                Exact = true
            }).ClickAsync();
            evidence.Current = LocalDemoSignInEvidence.Stage.Password;
            await CredentialsAsync(runtime);
            evidence.Current = LocalDemoSignInEvidence.Stage.FactorForm;
            await page.Locator(CodeField).WaitForAsync();
            evidence.Current = LocalDemoSignInEvidence.Stage.CodeSelection;
            sampled = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            code = FactorOracle.UnusedCode(seed!, usedCodes);
            usedCodes.Add(code);
            evidence.Current = LocalDemoSignInEvidence.Stage.FactorSubmission;
            await page.Locator(CodeField).FillAsync(code);
            evidence.Current = LocalDemoSignInEvidence.Stage.Callback;
            await LocalDemoNavigation.SubmitAsync(page, page.Locator(Submit), Client + WorkspacePath);
            await RequireWorkspaceSessionAsync();
            evidence.Current = LocalDemoSignInEvidence.Stage.Status;
            await RequireStatusAsync(true);
        }
        catch (Exception error)
        {
            throw await evidence.FailureAsync(page, error, seed, code, sampled);
        }
    }

    /// <summary>Opens the visible workspace and follows its explicit sign-in entry into the native ceremony.</summary>
    private async Task OpenWorkspaceSignInAsync()
    {
        var response = await page.GotoAsync(Client + WorkspacePath);
        Assert.Equal(SuccessStatus, response!.Status);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = WorkspaceSignedOut,
            Exact = true
        }).WaitForAsync();
        Assert.Equal(0, await page.Locator(DocumentationLinks).CountAsync());
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = WorkspaceSignIn,
            Exact = true
        }).ClickAsync();
    }

    /// <summary>Requires the real callback landing and rendered account details before the independent status oracle.</summary>
    private async Task RequireWorkspaceSessionAsync()
    {
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = WorkspaceSignedIn,
            Exact = true
        }).WaitForAsync();
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = WorkspaceView,
            Exact = true
        }).ClickAsync();
        await page.Locator(WorkspaceIdentity).WaitForAsync();
    }

    /// <summary>Submits only the actual page's password form; it cannot grant or inject an authenticated principal.</summary>
    private async Task CredentialsAsync(LocalDemoRuntime runtime)
    {
        await page.Locator(UsernameField).FillAsync(LocalDemoRuntime.Username);
        await page.Locator(PasswordField).FillAsync(runtime.Password);
        await page.Locator(Submit).ClickAsync();
    }

    /// <summary>Checks actual server-held authority through the normal nonrenewing status endpoint without printing identity fields.</summary>
    internal Task RequireStatusAsync(bool authenticated) => RequireStatusAsync(page, authenticated);

    /// <summary>Checks the same protected-session contract for the live browser or an isolated replay context.</summary>
    private static async Task RequireStatusAsync(IPage page, bool authenticated)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(LocalDemoNavigation.NavigationTimeoutMilliseconds);
        var response = await page.GotoAsync(StatusUrl, new()
        {
            WaitUntil = WaitUntilState.Commit,
            Timeout = LocalDemoNavigation.NavigationTimeoutMilliseconds
        });
        Assert.NotNull(response);
        Assert.True(response.Request.RedirectedFrom is null && string.Equals(response.Url, StatusUrl, StringComparison.Ordinal));
        Assert.Equal(SuccessStatus, response.Status);
        using var body = JsonDocument.Parse(await response.BodyAsync().WaitAsync(deadline.Token));
        Assert.Equal(authenticated, body.RootElement.GetProperty(AuthenticatedField).GetBoolean());
    }

    /// <summary>Checks the copied cookies in an isolated context while the original browser retains its own session.</summary>
    internal async Task RequireClientReplayAsync(Cookie[] cookies, bool authenticated)
    {
        await using var replay = await browser.NewContextAsync();
        LocalDemoNavigation.Configure(replay);
        await replay.AddCookiesAsync(cookies);
        await RequireStatusAsync(await replay.NewPageAsync(), authenticated);
    }

    /// <summary>Uses native browser Origin/antiforgery and separately confirms issuer logout after local success.</summary>
    internal async Task LogoutAsync(bool issuer)
    {
        await page.GotoAsync(Client + LogoutPath);
        await page.Locator(issuer ? IssuerChoice : LocalChoice).ClickAsync();
        await page.Locator(Main).Filter(new()
        {
            HasText = LocalSuccess
        }).WaitForAsync();
        if (issuer)
        {
            await page.Locator(IssuerLink).ClickAsync();
            await page.GetByRole(AriaRole.Button, new()
            {
                Name = ConfirmIssuer,
                Exact = true
            }).ClickAsync();
            await page.Locator(Main).Filter(new()
            {
                HasText = Unverified
            }).WaitForAsync();
        }
        await page.Locator(WorkspaceReturn).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = WorkspaceSignedOut,
            Exact = true
        }).WaitForAsync();
        await RequireStatusAsync(false);
    }

    /// <summary>Replays an actual issuer cookie in a separate context against current server-side authority in the same graph.</summary>
    internal async Task RequireIssuerReplayAsync(Cookie[] cookies, bool authenticated)
    {
        await using var replay = await browser.NewContextAsync();
        await replay.AddCookiesAsync(cookies);
        var page = await replay.NewPageAsync();
        var response = await page.GotoAsync(Issuer + SecurityPath);
        Assert.Equal(authenticated ? SuccessStatus : UnauthorizedStatus, response!.Status);
    }

    /// <summary>Retains actual protected cookies in memory for old-session and new-run invalidation checks.</summary>
    internal async Task<Cookie[]> CookiesAsync() => (await context.CookiesAsync()).Select(cookie => new Cookie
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

    /// <summary>Replays authentic earlier cookies without constructing any replacement session authority.</summary>
    internal async Task RestoreAsync(Cookie[] cookies)
    {
        await context.ClearCookiesAsync();
        await context.AddCookiesAsync(cookies);
    }

    /// <summary>Closes network/browser consumers before clearing the test-only retained enrollment seed.</summary>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await context.DisposeAsync();
        }
        finally
        {
            try
            {
                await browser.DisposeAsync();
            }
            finally { playwright.Dispose(); seed = null; usedCodes.Clear(); }
        }
    }
}
