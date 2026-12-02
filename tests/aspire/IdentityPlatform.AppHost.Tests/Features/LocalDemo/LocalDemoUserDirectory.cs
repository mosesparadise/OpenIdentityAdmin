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

    /// <summary>Finds the account provisioned through the demo command using the shipped navigation and search form.</summary>
    internal static async Task RequireAsync(IPage page, CancellationToken token)
    {
        var workspace = await page.GotoAsync(Workspace).WaitAsync(token);
        Assert.Equal(Success, workspace?.Status);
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
    }
    /// <summary>Matches the same-origin directory read carrying the submitted synthetic username.</summary>
    private static bool MatchesSearch(Uri address) =>
        address.GetLeftPart(UriPartial.Path) == new Uri(new Uri(Workspace), Collection).AbsoluteUri &&
        System.Web.HttpUtility.ParseQueryString(address.Query)[SearchParameter] == LocalDemoRuntime.Username;
}
