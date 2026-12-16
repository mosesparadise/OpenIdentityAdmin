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
        var completed = await JourneyAsync(environment, page, relyingParty, registration, null, true, BrowserConsent.Reuse);
        Assert.Equal(1, completed.Exchanges);
        var cancelled = await JourneyAsync(environment, page, relyingParty, registration, null, false, BrowserConsent.Forced);
        relyingParty.EndDenied(cancelled);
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
        var cancelled = await JourneyAsync(environment, page, relyingParty, registration, projection, approve: false);
        var after = await evidence.SnapshotAsync(applicationOnly: true);
        Assert.Equal(snapshot.Tokens.Length + 1, after.Tokens.Length);
        Assert.Equal(snapshot.Authorizations, after.Authorizations);
        Assert.Single(after.Interactions, value => value.State == ManagedLoginState.Denied);
        relyingParty.EndDenied(cancelled);
        var remembered = await JourneyAsync(environment, page, relyingParty, registration, projection, true, BrowserConsent.Remember);
        var reused = await JourneyAsync(environment, page, relyingParty, registration, projection, true, BrowserConsent.Reuse);
        var decisions = (await evidence.SnapshotAsync(applicationOnly: true)).Interactions.Where(value => value.ConsentAuthorizationId is not null).ToArray();
        Assert.Equal(RememberedInteractions, decisions.Length);
        Assert.Single(decisions.Select(value => value.ConsentAuthorizationId).Distinct());
        await BrowserSecretOracle.StorageAsync(page, [.. flow.Secrets, .. cancelled.Secrets, .. remembered.Secrets, .. reused.Secrets]);
    }

    /// <summary>Uses the current UI registration and shared real account ceremony without replacing issuer forms or relying-party checks.</summary>
    private static async Task<ManagedBrowserFlow> JourneyAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration, ManagedTokenProjection? projection, bool approve, BrowserConsent choice = BrowserConsent.Once)
    {
        var journey = environment.Issuer.Account.Journey;
        if (choice != BrowserConsent.Once)
        {
            var accepted = await IssuerContinuationProviderFixture.AcceptedCodesAsync(journey);
            await FactorOracle.PrepareUnusedCodeAsync(journey.Seed, accepted.ToHashSet(StringComparer.Ordinal), TestContext.Current.CancellationToken);
        }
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
