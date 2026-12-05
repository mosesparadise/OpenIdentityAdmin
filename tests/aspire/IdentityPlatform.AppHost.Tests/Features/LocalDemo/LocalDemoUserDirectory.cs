using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Browser;
using Microsoft.Playwright;

namespace IdentityPlatform.AppHost.Tests.Features.LocalDemo;

/// <summary>Verifies that the disposable graph's real BFF and API can serve the Users workspace under their runtime database principals.</summary>
internal static class LocalDemoUserDirectory
{
    private const string Workspace = "https://bff.dev.localhost:17444/";
    private const string Collection = "/bff/api/v1/users";
    private const string SearchParameter = "search";
    private const int Success = 200;
    private const string Users = "Users";
    private const string Search = "Search";
    private const string Prefix = "Username starts with";
    private const string Enabled = "Enabled";
    private const string Edit = "Edit ";
    private const string Protected = "This user is protected";
    private const string Back = "Back to users";

    /// <summary>Finds the provisioned account and persists an ordinary account through the deployed API database principal and shipped UI.</summary>
    internal static async Task RequireAsync(IPage page, CancellationToken token)
    {
        var workspace = await page.GotoAsync(Workspace).WaitAsync(token);
        Assert.Equal(Success, workspace?.Status);
        await RoleDirectoryBrowserJourney.RequireAsync(page).WaitAsync(token);
        var roleId = await RoleDirectoryBrowserJourney.CreateAsync(page, allowed: true).WaitAsync(token);
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Users,
            Exact = true
        }).ClickAsync().WaitAsync(token);
        await page.GetByLabel(Prefix, new()
        {
            Exact = true
        }).FillAsync(LocalDemoRuntime.Username).WaitAsync(token);
        var result = await page.RunAndWaitForResponseAsync(
            () => page.GetByRole(AriaRole.Button, new() { Name = Search, Exact = true }).ClickAsync(),
            response => MatchesSearch(new Uri(response.Url))).WaitAsync(token);
        Assert.Equal(Success, result.Status);
        var name = page.GetByRole(AriaRole.Cell, new()
        {
            Name = LocalDemoRuntime.Username,
            Exact = true
        });
        var row = page.GetByRole(AriaRole.Row).Filter(new()
        {
            Has = name
        });
        await row.GetByRole(AriaRole.Cell, new()
        {
            Name = Enabled,
            Exact = true
        }).WaitForAsync().WaitAsync(token);
        await RequireProtectedAsync(page, row).WaitAsync(token);
        await UserProfileBrowserJourney.RequireAsync(page, roleId!).WaitAsync(token);
    }

    /// <summary>Attempts to open the provisioned administrator through its own row and requires the protected-target response.</summary>
    private static async Task RequireProtectedAsync(IPage page, ILocator row)
    {
        var prefix = new Uri(new Uri(Workspace), Collection).AbsoluteUri + '/';
        var response = await page.RunAndWaitForResponseAsync(
            () => row.GetByRole(AriaRole.Button, new() { Name = Edit + LocalDemoRuntime.Username, Exact = true }).ClickAsync(),
            item => item.Request.Method == HttpMethod.Get.Method && item.Url.StartsWith(prefix, StringComparison.Ordinal) &&
                !item.Url[prefix.Length..].Contains('/'));
        Assert.Equal((int)HttpStatusCode.Conflict, response.Status);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Protected,
            Exact = true
        }).WaitForAsync();
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Back,
            Exact = true
        }).ClickAsync();
    }

    /// <summary>Matches the same-origin directory read carrying the submitted synthetic username.</summary>
    private static bool MatchesSearch(Uri address) =>
        address.GetLeftPart(UriPartial.Path) == new Uri(new Uri(Workspace), Collection).AbsoluteUri &&
        System.Web.HttpUtility.ParseQueryString(address.Query)[SearchParameter] == LocalDemoRuntime.Username;
}
