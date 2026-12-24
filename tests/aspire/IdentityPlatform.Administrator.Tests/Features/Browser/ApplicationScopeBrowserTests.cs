using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Accepts the actual shipped assignment UI with native authentication, persisted permission observations and retained browser accessibility gates.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "BrowserProtection")]
public sealed class ApplicationScopeBrowserTests(BootstrapFixture fixture)
{
    private static readonly string[] Themes = ["light", "dark"];
    private const int Ok = 200;
    private const string Resource = "browser-orders-api";
    private const string Permission = "scp:browser.orders.read";
    private const string Choice = "browser.orders.read — Read updated orders";
    private const string Confirmation = "#assignment-confirm";
    private const string Heading = "#application-scopes-heading";
    private const string Save = "Save scope assignment";
    private const string Enter = "Enter";
    private const string SearchField = "#assignment-scope-search";
    private const string Search = "Search scopes";
    private const string Missing = "absent";
    private const string Selected = "Selected additional scopes (1/32)";
    private const string Blocked = "Saved assignment: additional scopes require explicit user consent";
    private const string Empty = "Saved assignment: no additional scopes.";
    private const string Remove = "Remove browser.orders.read";
    private const string Assigned = "ApplicationScopesAssigned";

    private const string Applications = "/applications";
    private const string DetailsPrefix = "View details for ";
    private const string NoMatches = "No matching scopes.";
    private const string ConfirmationError = "Confirm the scope change before saving.";
    private const string Put = "PUT";
    private const string Appearance = "Appearance";
    private const int ClearedRevisionIncrement = 3;
    private const int AssignedPermissions = 5;
    private const int OriginalPermissions = 4;
    private const int CompletedAudits = 3;

    /// <summary>Real catalogue and application forms precede explicit checked assignment and removal; native rows, one-send counts, focus, storage, themes and reflow are verified.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_CurrentAdministrator_When_AssignmentUiSavesAndClears_Then_VisibleWarningsMatchNativePermissionsAndAccessibleRecovery(string provider) =>
        AdministratorBrowserEvidence.RunAsync(() => RunAsync(provider));

    /// <summary>Creates each prerequisite through production browser routes, with independently hosted API and shared current-factor clock.</summary>
    private async Task RunAsync(string provider)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock, configureIssuer: ManagedOfflineTests.Enable);
        await using var browser = await BrowserSession.CreateAsync();
        await using var relyingParty = new ManagedBrowserRelyingParty();
        await relyingParty.StartAsync(environment.Profile.Issuer);
        var page = await browser.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        await CatalogueBrowserJourney.CreateAudienceAsync(page, environment.Profile.ClientUri);
        await using var observer = environment.Issuer.Account.CreateScope();
        var database = observer.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var audience = await database.Set<IdentityPlatform.Infrastructure.Features.Catalogue.ApiAudience>().AsNoTracking()
            .SingleAsync(row => row.Resource == Resource, TestContext.Current.CancellationToken);
        await CatalogueBrowserJourney.CreateScopeAsync(page, environment.Profile.ClientUri, audience.Id);
        var registration = await ApplicationEditorJourney.RunAsync(page, environment.Profile.ClientUri, environment.Profile.Issuer, clock.GetUtcNow(), callback: relyingParty.Callback);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Applications).AbsoluteUri);
        await Button(page, DetailsPrefix + registration.ClientId).ClickAsync();
        var before = await ApplicationUpdateSnapshot.ReadAsync(database, registration.Id, TestContext.Current.CancellationToken);
        await AssignAsync(page, environment.Profile.ClientUri, registration.Id);
        await RequireAsync(database, registration.Id, before.Policy.Revision + 1, true);
        await ApplicationScopeConsentEvidence.RunAsync(environment, page, relyingParty, registration);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Applications).AbsoluteUri);
        await Button(page, DetailsPrefix + registration.ClientId).ClickAsync();
        await StaleAsync(page, environment.Profile.ClientUri, registration.Id);
        await Button(page, Remove).ClickAsync();
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        await SaveAsync(page, environment.Profile.ClientUri, registration.Id, Empty);
        await RequireAsync(database, registration.Id, before.Policy.Revision + ClearedRevisionIncrement, false);
        await PresentationAsync(page);
        // Consent administration needs its own fresh MFA after catalogue and assignment checks.
        await ApplicationScopeConsentEvidence.SignInAsync(environment, page);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, Applications).AbsoluteUri);
        await Button(page, DetailsPrefix + registration.ClientId).ClickAsync();
        await DecisionsAsync(environment, page, relyingParty, registration);
        await ApplicationScopeConsentEvidence.SignInAsync(environment, page);
        await SubjectBrowserEvidence.RequireAsync(environment, page, provider);
    }

    /// <summary>Withdraw a privileged decision, then leave the independently approved sign-in for subject revocation.</summary>
    private static async Task DecisionsAsync(BrowserHttpsFixture environment, IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration)
    {
        await ConsentAsync(page, environment.Profile.ClientUri, registration.Id);
        await WorkspacePresentation.RequireStorageAsync(page);
        await ApplicationScopeConsentEvidence.PreapprovedAsync(environment, page, relyingParty, registration, async () =>
        {
            await page.GotoAsync(new Uri(environment.Profile.ClientUri, Applications).AbsoluteUri);
            await Button(page, DetailsPrefix + registration.ClientId).ClickAsync();
            await ConsentAsync(page, environment.Profile.ClientUri, registration.Id, withdraw: true);
            await WorkspacePresentation.RequireStorageAsync(page);
        });
        await Button(page, CancelReview).PressAsync(Enter);
        await ConsentAsync(page, environment.Profile.ClientUri, registration.Id, offline: true);
        await ApplicationScopeConsentEvidence.OfflineDecisionsAsync(environment, page, relyingParty, registration);
    }

    private const string CancelReview = "Cancel consent review";

    /// <summary>Cancel the first review, confirm the next once by keyboard and observe the saved policy from a fresh read.</summary>
    private static async Task ConsentAsync(IPage page, Uri origin, string id, bool withdraw = false, bool offline = false)
    {
        const string Explicit = "explicit", Restored = "Explicit consent", Offline = "offline", Optional = "Explicit consent with optional offline access";
        const string Open = "Review sign-in consent", Preview = "Preview consent change", Confirm = "Confirm consent change";
        const string Cancel = "Cancel consent review", Mode = "#consent-mode", Reason = "#consent-reason", Verified = "#consent-verified";
        const string First = "first-party", Configuration = "configuration", Accept = "#consent-confirm", Saved = "Trusted first-party";
        const string Prefix = "/bff/api/v1/applications/", Suffix = "/access-policy", Strong = "strong";
        var route = new Uri(origin, Prefix + Uri.EscapeDataString(id) + Suffix).AbsoluteUri;
        using var submissions = new ApplicationSubmission(page, Put, route);
        foreach (var cancel in new[] { true, false })
        {
            await Button(page, Open).PressAsync(Enter);
            await page.Locator(Mode).SelectOptionAsync(withdraw ? Explicit : offline ? Offline : First);
            if (!withdraw && !offline)
            {
                await page.Locator(Verified).CheckAsync();
            }
            await page.Locator(Reason).SelectOptionAsync(Configuration);
            await Button(page, Preview).PressAsync(Enter);
            await Assertions.Expect(page.Locator(Accept)).ToBeVisibleAsync();
            if (cancel)
            {
                await Button(page, Cancel).PressAsync(Enter);
            }
        }
        await PresentationAsync(page);
        await page.Locator(Accept).CheckAsync();
        var response = await page.RunAndWaitForResponseAsync(() => Button(page, Confirm).PressAsync(Enter),
            value => value.Request.Method == Put && value.Url == route);
        Assert.Equal(Ok, response.Status);
        await Button(page, Open).PressAsync(Enter);
        await Assertions.Expect(page.Locator(Strong).Filter(new()
        {
            HasText = withdraw ? Restored : offline ? Optional : Saved
        })).ToBeVisibleAsync();
        submissions.RequireOnce();
    }

    /// <summary>Search excludes the selected entry without dropping it; unchecked confirmation produces no dispatch before one explicit keyboard save.</summary>
    private static async Task AssignAsync(IPage page, Uri origin, string id)
    {
        await Assertions.Expect(page.GetByText(Empty, new()
        {
            Exact = false
        })).ToBeVisibleAsync();
        await page.GetByLabel(Choice, new()
        {
            Exact = true
        }).CheckAsync();
        await page.Locator(SearchField).FillAsync(Missing);
        await Button(page, Search).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(NoMatches, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.GetByRole(AriaRole.Heading, new()
        {
            Name = Selected,
            Exact = true
        })).ToBeVisibleAsync();
        using var submissions = new ApplicationSubmission(page, Put, new Uri(origin, ApplicationScopeHttpTests.Path(id)).AbsoluteUri);
        await Button(page, Save).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(ConfirmationError, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        await PresentationAsync(page);
        await page.Locator(Confirmation).CheckAsync();
        await Assertions.Expect(page.GetByText(ConfirmationError)).ToHaveCountAsync(0);
        await Button(page, Save).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Blocked, new()
        {
            Exact = false
        })).ToBeVisibleAsync();
        submissions.RequireOnce();
    }

    /// <summary>An independent authenticated editor advances the same aggregate; the original explicit save then restores focus to actionable stale-state recovery.</summary>
    private static async Task StaleAsync(IPage page, Uri origin, string id)
    {
        const string Details = "View details for browser-managed-editor";
        const string ReloadAssignment = "Reload application details";
        const string Stale = "The application changed. Reload its details and review the assignment before saving.";
        await using var context = await ApplicationEditorJourney.ConcurrentAsync(page);
        var peer = await context.NewPageAsync();
        await peer.GotoAsync(new Uri(origin, Applications).AbsoluteUri);
        await Button(peer, Details).ClickAsync();
        await Assertions.Expect(peer.GetByText(Blocked, new()
        {
            Exact = false
        })).ToBeVisibleAsync();
        await SaveAsync(peer, origin, id, Blocked);
        await Button(page, Remove).ClickAsync();
        await page.Locator(Confirmation).CheckAsync();
        await Button(page, Save).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Stale, new()
        {
            Exact = true
        })).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator(Heading)).ToBeFocusedAsync();
        await PresentationAsync(page);
        await Button(page, ReloadAssignment).PressAsync(Enter);
        await Assertions.Expect(page.GetByText(Blocked, new()
        {
            Exact = false
        })).ToBeVisibleAsync();
    }

    /// <summary>Waits for catalogue readiness inside the original response budget before one keyboard write and its independently read saved-state warning.</summary>
    private static async Task SaveAsync(IPage page, Uri origin, string id, string expected)
    {
        using var submissions = new ApplicationSubmission(page, Put, new Uri(origin, ApplicationScopeHttpTests.Path(id)).AbsoluteUri);
        await page.Locator(Confirmation).CheckAsync();
        var response = await page.RunAndWaitForResponseAsync(async () =>
        {
            var save = Button(page, Save);
            await Assertions.Expect(save).ToBeEnabledAsync();
            await save.PressAsync(Enter);
        },
            value => value.Request.Method == Put && value.Url == new Uri(origin, ApplicationScopeHttpTests.Path(id)).AbsoluteUri);
        Assert.Equal(Ok, response.Status);
        await Assertions.Expect(page.GetByText(expected, new()
        {
            Exact = false
        })).ToBeVisibleAsync();
        submissions.RequireOnce();
    }

    /// <summary>Reads actual database rows after publication and permits exactly the expected assignment, revision and audit count.</summary>
    private static async Task RequireAsync(PlatformDbContext database, string id, long revision, bool assigned)
    {
        var token = TestContext.Current.CancellationToken;
        var native = await database.Set<OpenIddictEntityFrameworkCoreApplication>().AsNoTracking().SingleAsync(row => row.Id == id, token);
        var permissions = JsonSerializer.Deserialize<string[]>(native.Permissions!)!;
        Assert.Equal(assigned, permissions.Contains(Permission, StringComparer.Ordinal));
        Assert.Equal(assigned ? AssignedPermissions : OriginalPermissions, permissions.Length);
        Assert.Equal(revision, (await database.Set<ApplicationPolicy>().AsNoTracking().SingleAsync(row => row.ApplicationId == id, token)).Revision);
        Assert.Equal(assigned ? 1 : CompletedAudits, await database.Set<IdentityPlatform.Infrastructure.Features.Identity.Persistence.SecurityAuditIntent>()
            .CountAsync(row => row.TargetId == id && row.Event == Assigned, token));
    }

    /// <summary>Retains shared axe, contrast, touch targets and three-width reflow checks for both supported themes.</summary>
    private static async Task PresentationAsync(IPage page)
    {
        foreach (var theme in Themes)
        {
            await page.GetByRole(AriaRole.Combobox, new()
            {
                Name = Appearance
            }).SelectOptionAsync(theme);
            await WorkspacePresentation.RequireStateAsync(page);
        }
    }

    /// <summary>Resolves the exact visible action rather than relying on implementation callbacks.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
}
