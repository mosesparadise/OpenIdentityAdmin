using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the shipped Users view with a genuine Identity login, current persisted grants and ordinary unenrolled targets.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "Accounts")]
public sealed class UserDirectoryBrowserTests(BootstrapFixture fixture)
{
    private const string Pending = "#user-pending";
    private const string Filter = "#user-search";
    private const string DraftMessage = "Search to apply";
    private const string Clear = "Clear search";
    private const string Enter = "Enter";
    private const string DirectoryHeading = "#user-state";
    private const string Users = "Users";
    private const string UsersPath = "/users";
    private const string SignedIn = "You’re signed in";
    private const string SearchLabel = "Username starts with";
    private const string Search = "Search";
    private const string Table = "Users, page 1";
    private const string LiteralPrefix = "diR%";
    private const string BroaderPrefix = "Dir";
    private const string Disabled = "Disabled";
    private const string Anonymous = "Sign in to view users";
    private const string Restricted = "User access is restricted";
    private const string Appearance = "Appearance";
    private const string Light = "light";
    private const string Dark = "dark";

    /// <summary>Searches as an auditor, edits an ordinary account as an identity administrator, and requires subsequent write and read revocations to take effect.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_OrdinaryUsers_When_AuditorSearchesAndLosesAccess_Then_TheBrowserShowsOnlyCurrentDirectoryData(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, recovery: true);
            await RecoverySettingsBrowserJourney.RequireAsync(environment);
            var account = environment.Issuer.Account;
            var ids = await UserDirectoryData.SeedAsync(account);
            await using var session = await BrowserSession.CreateAsync();
            var page = await session.Context.NewPageAsync();
            await OpenAdministratorAsync(environment, page);
            await GovernedRoleBrowserJourney.RequireAsync(environment, page);
            await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
            await RoleDirectoryPaging.VerifyAsync(page, account, RequirePresentationAsync);
            await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
            var roleId = await RoleDirectoryBrowserJourney.CreateAsync(page, allowed: true);
            await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
            await OpenUsersAsync(page);
            await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
            await page.ReloadAsync();
            await UserClaimBrowserJourney.RequireAsync(page, UserDirectoryData.WildcardDecoy, ids[UserDirectoryData.WildcardDecoy],
                active => SearchAsync(active, UserDirectoryData.WildcardDecoy, HttpStatusCode.OK), RequirePresentationAsync);
            var item = await UserProfileBrowserJourney.RequireAsync(page, roleId!, RequirePresentationAsync, id => UserDirectoryData.LockAsync(account, id), recovery: true);
            await GrantState.SetMembershipsAsync(account, GrantCases.Auditor);
            await UserProfileBrowserJourney.RequireDeniedAsync(page, item);
            await SearchAsync(page, LiteralPrefix, HttpStatusCode.OK);
            await CheckDraftAsync(page, ids[UserDirectoryData.Second]);
            await WorkspacePresentation.RequireStorageAsync(page);
            await GrantState.RemoveClaimAsync(account, GrantCases.Auditor, UserDirectoryData.ReadGrant);
            await SearchAsync(page, BroaderPrefix, HttpStatusCode.Forbidden);
            await HeadingAsync(page, Restricted);
            Assert.Equal(0, await page.GetByRole(AriaRole.Table).CountAsync());
            Assert.Equal(0, await page.GetByText(ids[UserDirectoryData.Second], new()
            {
                Exact = true
            }).CountAsync());
            await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
            await DeletionBrowserJourney.RequireAsync(environment, provider, page, new Uri(item).Segments[^1], RequirePresentationAsync);
            Assert.Equal(1, environment.TokenRequests);
        });

    /// <summary>Opens the workspace anonymously, then completes the genuine administrator password and factor journey.</summary>
    private static async Task OpenAdministratorAsync(BrowserHttpsFixture environment, IPage page)
    {
        await page.Clock.SetFixedTimeAsync(environment.Issuer.Account.Journey.Clock.Now.UtcDateTime);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, UsersPath).AbsoluteUri);
        await HeadingAsync(page, Anonymous);
        await BrowserHttpsJourney.BeginAsync(environment, page);
        await BrowserHttpsJourney.PasswordAsync(environment, page);
        await BrowserHttpsJourney.FactorAsync(environment, page);
        await HeadingAsync(page, SignedIn);
        await AuditBrowserJourney.RequireAsync(page, environment.Issuer.Account, RequirePresentationAsync);
    }

    /// <summary>Opens the Users workspace through its navigation link and requires live directory authority.</summary>
    private static Task OpenUsersAsync(IPage page) => RequireResponseAsync(page,
        () => page.GetByRole(AriaRole.Link, new() { Name = Users, Exact = true }).ClickAsync(), HttpStatusCode.OK);

    /// <summary>Checks each live editor in both themes across the retained keyboard, reflow and accessibility viewports.</summary>
    internal static async Task RequirePresentationAsync(IPage page)
    {
        var appearance = page.GetByRole(AriaRole.Combobox, new()
        {
            Name = Appearance
        });
        foreach (var theme in new[] { Light, Dark })
        {
            await appearance.SelectOptionAsync(theme);
            await WorkspacePresentation.RequireStateAsync(page);
        }
        await WorkspacePresentation.RequireStorageAsync(page);
    }

    /// <summary>Verifies pending input leaves the applied rows intact until a keyboard reset loads the unfiltered directory.</summary>
    private static async Task CheckDraftAsync(IPage page, string disabledId)
    {
        const string draft = "draft-unsubmitted";
        var pending = page.Locator(Pending);
        var field = page.Locator(Filter);
        await field.FillAsync(draft);
        await Assertions.Expect(pending).ToContainTextAsync(DraftMessage);
        await Assertions.Expect(pending).Not.ToContainTextAsync(draft);
        await RequireRowsAsync(page, disabledId);
        var clear = page.GetByRole(AriaRole.Button, new()
        {
            Name = Clear,
            Exact = true
        });
        await RequireResponseAsync(page, () => clear.PressAsync(Enter), HttpStatusCode.OK);
        await Assertions.Expect(page.Locator(DirectoryHeading)).ToBeFocusedAsync();
        await Assertions.Expect(field).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(pending).ToBeEmptyAsync();
    }

    /// <summary>Checks visible status and native identity for the disabled account, including literal exclusion of its unrelated neighbour.</summary>
    private static async Task RequireRowsAsync(IPage page, string disabledId)
    {
        var table = page.GetByRole(AriaRole.Table, new()
        {
            Name = Table,
            Exact = true
        });
        var disabled = table.GetByRole(AriaRole.Row).Filter(new()
        {
            HasText = UserDirectoryData.Second
        });
        await disabled.GetByRole(AriaRole.Cell, new()
        {
            Name = Disabled,
            Exact = true
        }).WaitForAsync();
        Assert.True(await disabled.GetByText(disabledId, new()
        {
            Exact = true
        }).IsVisibleAsync());
        Assert.True(await table.GetByText(UserDirectoryData.First, new()
        {
            Exact = true
        }).IsVisibleAsync());
        Assert.Equal(0, await table.GetByText(UserDirectoryData.WildcardDecoy, new()
        {
            Exact = true
        }).CountAsync());
    }

    /// <summary>Submits an accessible labelled filter using the UI and captures the result for that exact directory route.</summary>
    private static async Task SearchAsync(IPage page, string prefix, HttpStatusCode expected)
    {
        await page.GetByLabel(SearchLabel, new()
        {
            Exact = true
        }).FillAsync(prefix);
        await RequireResponseAsync(page, () => page.GetByRole(AriaRole.Button, new() { Name = Search, Exact = true }).ClickAsync(), expected);
    }

    /// <summary>Observes genuine BFF traffic without intercepting requests or supplying their results.</summary>
    private static async Task RequireResponseAsync(IPage page, Func<Task> action, HttpStatusCode expected)
    {
        var response = await page.RunAndWaitForResponseAsync(action, value => new Uri(value.Url).AbsolutePath == UserDirectoryData.BrowserCollection);
        Assert.Equal((int)expected, response.Status);
    }

    /// <summary>Waits only for the exact accessible heading representing the expected credential state.</summary>
    private static Task HeadingAsync(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true }).WaitForAsync();
}
