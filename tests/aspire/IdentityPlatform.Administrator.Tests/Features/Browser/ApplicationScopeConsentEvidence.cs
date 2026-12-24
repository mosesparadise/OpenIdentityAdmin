using System.Net.Http.Headers;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Continues the same UI-created scope and assigned application through genuine retained-engine consent, tokens and UserInfo.</summary>
internal static class ApplicationScopeConsentEvidence
{
    /// <summary>The newly designated client still requires password and MFA. Forced review allows cancellation with no callback.</summary>
    internal static async Task PreapprovedAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration, Func<Task> withdraw)
    {
        // Force and cancel review first. The subsequent silent consent decision must still
        // succeed, and its short-lived token must be current when withdrawal begins.
        var cancelled = await JourneyAsync(environment, page, relyingParty, registration, null, false, BrowserConsent.Forced);
        relyingParty.EndDenied(cancelled);
        var completed = await JourneyAsync(environment, page, relyingParty, registration, null, true, BrowserConsent.Reuse);
        Assert.Equal(1, completed.Exchanges);
        using var transport = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(BackchannelSeconds)
        };
        transport.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(Bearer, completed.Body.GetProperty(AccessField).GetString());
        var endpoint = new Uri(environment.Profile.Issuer, ManagedConsentTest.UserInfo);
        using var before = await transport.GetAsync(endpoint, TestContext.Current.CancellationToken);
        await ManagedConsentTest.RequireAsync(before, environment.Issuer.Account.ActorId, email: null, verified: false);
        await withdraw();
        using var after = await transport.GetAsync(endpoint, TestContext.Current.CancellationToken);
        await ManagedConsentTest.DeniedAsync(after);
    }

    /// <summary>Verify all three decisions and personal withdrawal with real browser forms and a server-side relying party.</summary>
    internal static async Task OfflineDecisionsAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration)
    {
        var cancelled = await JourneyAsync(environment, page, relyingParty, registration, null, false, BrowserConsent.Offline);
        relyingParty.EndDenied(cancelled);
        const string security = "/account/administrator/security", withdraw = "Withdraw offline access", enter = "Enter";
        const string scope = "openid offline_access", refresh = "refresh_token";
        var once = await JourneyAsync(environment, page, relyingParty, registration, null, true, BrowserConsent.SignInOnly);
        Assert.False(once.Body.TryGetProperty(refresh, out _));
        var approved = await JourneyAsync(environment, page, relyingParty, registration, new ManagedTokenProjection(scope), true, BrowserConsent.Offline);
        Assert.True(!string.IsNullOrEmpty(approved.Body.GetProperty(refresh).GetString()));
        await page.GotoAsync(new Uri(environment.Profile.Issuer, security).AbsoluteUri);
        var button = page.GetByRole(AriaRole.Button, new()
        {
            Name = withdraw,
            Exact = true
        });
        await Assertions.Expect(button).ToBeVisibleAsync();
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
        await button.PressAsync(enter);
        await Assertions.Expect(button).ToHaveCountAsync(0);
        await BrowserSecretOracle.StorageAsync(page, [.. approved.Secrets, .. once.Secrets]);
    }

    private const string Requested = "browser.orders.read openid";
    private const string Resource = "browser-orders-api";
    private const string ConsentHeading = "Review access";
    private const string ScopeList = "#requested-scopes";
    private const string ScopeName = "browser.orders.read";
    private const string Description = "Read your order history";
    private const string AccessField = "access_token";
    private const string Bearer = "Bearer";
    private const int RememberedInteractions = 2;
    private const int BackchannelSeconds = 12;

    /// <summary>Approves one real extended flow and cancels another, preserving native cryptographic and durable no-extra-issuance controls.</summary>
    internal static async Task RunAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty, ApplicationEditorRegistration registration)
    {
        using var transport = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(BackchannelSeconds)
        };
        var evidence = new ManagedTokenEvidenceContext(environment, transport, registration.Id, registration.ClientId, environment.Issuer.Account.CreateScope);
        var projection = new ManagedTokenProjection(Requested, Resource);
        var flow = await JourneyAsync(environment, page, relyingParty, registration, projection, approve: true);
        var snapshot = await evidence.SnapshotAsync(applicationOnly: true);
        var row = Assert.Single(snapshot.Interactions);
        await ManagedTokenOracle.ValidateAsync(evidence, flow.Nonce, row.RequestId!, flow.Body, row.UserId!, applicationOnly: true, projection: projection);
        await ManagedTokenEvidence.IssuanceAuditAsync(evidence, applicationOnly: true);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(environment.Profile.Issuer, ManagedConsentTest.UserInfo));
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, flow.Body.GetProperty(AccessField).GetString());
        using var response = await transport.SendAsync(request, TestContext.Current.CancellationToken);
        await ManagedConsentTest.RequireAsync(response, row.UserId!, null, false);
        var remembered = await JourneyAsync(environment, page, relyingParty, registration, projection, true, BrowserConsent.Remember);
        var reused = await JourneyAsync(environment, page, relyingParty, registration, projection, true, BrowserConsent.Reuse);
        var decisions = (await evidence.SnapshotAsync(applicationOnly: true)).Interactions.Where(value => value.ConsentAuthorizationId is not null).ToArray();
        Assert.Equal(RememberedInteractions, decisions.Length);
        Assert.Single(decisions.Select(value => value.ConsentAuthorizationId).Distinct());
        await PersonalAsync(environment, page, transport, flow, remembered, reused);
        // Check withdrawal while the independent access token is live. A separate cancellation
        // includes another MFA ceremony and both theme scans, which can outlast that token.
        var beforeCancellation = await evidence.SnapshotAsync(applicationOnly: true);
        var cancelled = await JourneyAsync(environment, page, relyingParty, registration, projection, approve: false);
        var after = await evidence.SnapshotAsync(applicationOnly: true);
        Assert.Equal(beforeCancellation.Tokens.Length + 1, after.Tokens.Length);
        Assert.Equal(beforeCancellation.Authorizations, after.Authorizations);
        Assert.Single(after.Interactions, value => value.State == ManagedLoginState.Denied);
        relyingParty.EndDenied(cancelled);
        // Begin the operator phase with a new password and MFA ceremony after the account-holder journeys.
        await SignInAsync(environment, page);
        await OperatorAsync(environment, page);
        await BrowserSecretOracle.StorageAsync(page, [.. flow.Secrets, .. cancelled.Secrets, .. remembered.Secrets, .. reused.Secrets]);
    }

    private const string Enter = "Enter", Space = "Space", Security = "/account/administrator/security";
    private const string Remembered = "Remembered consent", Form = "form", Withdraw = "Withdraw access";
    private const string Directory = "/grants", Tokens = "Token metadata", Sessions = "Local sessions", Grants = "Authorizations";
    private const string Revoke = "Revoke", Confirm = "Confirm revocation", Choice = "#reason", Review = "security-review";
    private const string Completed = "Authorization revoked.", Table = "tbody tr", Appearance = "Appearance";
    private static readonly string[] Themes = ["light", "dark"];

    /// <summary>Withdraw remembered consent by keyboard and require both dependent failures and a surviving independent grant.</summary>
    private static async Task PersonalAsync(BrowserHttpsFixture environment, IPage page, HttpClient transport,
        ManagedBrowserFlow independent, ManagedBrowserFlow remembered, ManagedBrowserFlow reused)
    {
        await page.GotoAsync(new Uri(environment.Profile.Issuer, Security).AbsoluteUri);
        var form = page.Locator(Form).Filter(new()
        {
            HasText = Remembered
        });
        var button = form.GetByRole(AriaRole.Button, new()
        {
            Name = Withdraw,
            Exact = true
        });
        await Assertions.Expect(button).ToBeVisibleAsync();
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
        await form.GetByRole(AriaRole.Checkbox).PressAsync(Space);
        await button.PressAsync(Enter);
        await Assertions.Expect(button).ToHaveCountAsync(0);
        foreach (var flow in new[] { remembered, reused, independent })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(environment.Profile.Issuer, ManagedConsentTest.UserInfo));
            request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, flow.Body.GetProperty(AccessField).GetString());
            using var response = await transport.SendAsync(request, TestContext.Current.CancellationToken);
            if (ReferenceEquals(flow, independent))
            {
                await ManagedConsentTest.RequireAsync(response, environment.Issuer.Account.ActorId, null, false);
            }
            else
            {
                await ManagedConsentTest.DeniedAsync(response);
            }
        }
    }

    /// <summary>Exercise both themes, session and token tabs and the remaining grant's proof-bearing command.</summary>
    private static async Task OperatorAsync(BrowserHttpsFixture environment, IPage page)
    {
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Directory).AbsoluteUri);
        var revoke = page.GetByRole(AriaRole.Button, new()
        {
            Name = Revoke,
            Exact = true
        });
        await Assertions.Expect(revoke).ToHaveCountAsync(1);
        foreach (var theme in Themes)
        {
            await page.GetByRole(AriaRole.Combobox, new()
            {
                Name = Appearance
            }).SelectOptionAsync(theme);
            await WorkspacePresentation.RequireStateAsync(page);
        }
        foreach (var name in new[] { Tokens, Sessions, Grants })
        {
            await page.GetByRole(AriaRole.Button, new()
            {
                Name = name,
                Exact = true
            }).PressAsync(Enter);
            await Assertions.Expect(page.GetByRole(AriaRole.Table, new()
            {
                Name = name
            }).Locator(Table).First).ToBeVisibleAsync();
        }
        await CancelAuthorizationAsync(page, revoke);
        await revoke.PressAsync(Enter);
        await Assertions.Expect(page.Locator(Choice)).ToHaveValueAsync(string.Empty);
        await page.Locator(Choice).SelectOptionAsync(Review);
        await WorkspacePresentation.RequireStateAsync(page);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Confirm,
            Exact = true
        }).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Completed, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(Table).First).ToBeVisibleAsync();
        await Assertions.Expect(revoke).ToHaveCountAsync(0);
    }

    private const string Cancel = "Cancel", Target = "#authorization-target", Authorization = "td:nth-child(3)";
    private const string From = "#from", Until = "#until", Date = "2026-01-01", Apply = "Apply filters", Pending = "#access-pending";
    private const string RangeError = "#access-error", PendingText = "Apply filters to update";

    /// <summary>Checks date feedback against the applied rows and returns focus to the exact cancelled authorization.</summary>
    private static async Task CancelAuthorizationAsync(IPage page, ILocator revoke)
    {
        await page.Locator(From).FillAsync(Date);
        await Assertions.Expect(page.Locator(Pending)).ToContainTextAsync(PendingText);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Apply,
            Exact = true
        }).PressAsync(Enter);
        await Assertions.Expect(page.Locator(Until)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(RangeError)).ToBeVisibleAsync();
        await page.Locator(From).FillAsync(string.Empty);
        await Assertions.Expect(page.Locator(RangeError)).ToBeHiddenAsync();
        await Assertions.Expect(page.Locator(Pending)).ToBeEmptyAsync();
        var row = page.Locator(Table).Filter(new()
        {
            Has = revoke
        });
        var id = await row.Locator(Authorization).InnerTextAsync();
        Assert.True(Guid.TryParse(id, out _));
        await revoke.PressAsync(Enter);
        await Assertions.Expect(page.Locator(Target)).ToContainTextAsync(id);
        await page.Locator(Choice).SelectOptionAsync(Review);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Cancel,
            Exact = true
        }).PressAsync(Enter);
        await Assertions.Expect(revoke).ToBeFocusedAsync();
    }

    /// <summary>Begin a separate administrator phase through the real password and MFA forms.</summary>
    internal static async Task SignInAsync(BrowserHttpsFixture environment, IPage page)
    {
        await PrepareFactorAsync(environment);
        await BrowserHttpsJourney.SignInAsync(environment, page, workspace: true);
    }

    /// <summary>Wait for an unused synthetic factor before starting the bounded browser request.</summary>
    private static async Task PrepareFactorAsync(BrowserHttpsFixture environment)
    {
        var journey = environment.Issuer.Account.Journey;
        var accepted = await IssuerContinuationProviderFixture.AcceptedCodesAsync(journey);
        await FactorOracle.PrepareUnusedCodeAsync(journey.Seed, accepted.ToHashSet(StringComparer.Ordinal), TestContext.Current.CancellationToken);
    }

    /// <summary>Uses the current UI registration and shared real account ceremony without replacing issuer forms or relying-party checks.</summary>
    private static async Task<ManagedBrowserFlow> JourneyAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration, ManagedTokenProjection? projection, bool approve, BrowserConsent choice = BrowserConsent.Once)
    {
        var journey = environment.Issuer.Account.Journey;
        await PrepareFactorAsync(environment);
        return await ManagedBrowserJourney.RunAsync(page, relyingParty, registration, journey.Lease.Username, journey.Lease.Password,
            () => IssuerContinuationProviderFixture.UnusedCodeAsync(journey), environment.Issuer.Account.ActorId, approve,
            choice == BrowserConsent.Once ? PresentationAsync : choice == BrowserConsent.Forced ? ForcedAsync :
                choice == BrowserConsent.Offline ? OfflineAsync : null, projection, choice);
    }

    /// <summary>Verify separate affirmative and sign-in-only actions, the absolute deadline and a visible withdrawal path.</summary>
    private static async Task OfflineAsync(IPage page)
    {
        const string offline = "#consent-offline", once = "#consent-approve", deadline = "#offline-details time";
        const string details = "#offline-details", withdraw = "Withdraw offline access";
        const string cancel = "#consent-deny";
        if (await page.GetByRole(AriaRole.Heading, new()
        {
            Name = ConsentHeading,
            Exact = true
        }).CountAsync() != 0)
        {
            await Assertions.Expect(page.Locator(offline)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(cancel)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(once)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(deadline)).ToBeVisibleAsync();
            await Assertions.Expect(page.Locator(details)).ToContainTextAsync(withdraw);
        }
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
    }

    /// <summary>Only a one-time decision may be presented for a forced exception. Verify both themes and accessible controls.</summary>
    private static async Task ForcedAsync(IPage page)
    {
        const string Remember = "#consent-remember";
        Assert.Equal(0, await page.Locator(Remember).CountAsync());
        Assert.Equal(0, await page.Locator(ScopeList).CountAsync());
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
    }

    /// <summary>Checks visible scope/resource/disclosure and both themes with existing keyboard/reflow and sanitized axe assertions.</summary>
    private static async Task PresentationAsync(IPage page)
    {
        if (await page.GetByRole(AriaRole.Heading, new()
        {
            Name = ConsentHeading,
            Exact = true
        }).CountAsync() != 0)
        {
            await Assertions.Expect(page.Locator(ScopeList)).ToContainTextAsync(ScopeName);
            await Assertions.Expect(page.Locator(ScopeList)).ToContainTextAsync(Resource);
            await Assertions.Expect(page.Locator(ScopeList)).ToContainTextAsync(Description);
        }
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
    }
}
