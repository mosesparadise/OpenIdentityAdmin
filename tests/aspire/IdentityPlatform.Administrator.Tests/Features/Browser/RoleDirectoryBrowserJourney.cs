using System.Net;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Searches persisted roles through the shipped workspace and checks withdrawal under the same browser cookie.</summary>
internal static class RoleDirectoryBrowserJourney
{
    internal const string ReadGrant = "roles.read";
    private const string Roles = "Roles", Auditor = "Auditor", Prefix = "aUDi", Label = "Role name starts with";
    private const string Search = "Search", Reserved = "Reserved", Collection = "/bff/api/v1/roles";
    private const string Reload = "Reload roles", Restricted = "Role access is restricted";
    private const string Current = "aria-current", Page = "page", Active = "nav [aria-current=page]";

    private const string Create = "Create role", Cancel = "Cancel", RoleName = "Role name", Created = "Role created.";
    private const string Custom = "Custom", Sample = "Reporting team", Cleared = "Back to roles";
    private const string Reopen = "#create-role:focus", Refreshed = "#role-state:focus", Enter = "Enter";
    private const string Invalid = "Enter a role name", Denied = "Creating roles requires";

    /// <summary>Submits through the shipped form and finds the committed custom role using the directory.</summary>
    internal static async Task<string?> CreateAsync(IPage page, bool allowed)
    {
        await OpenEditorAsync(page);
        await ObserveAsync(page, Cancel, HttpStatusCode.OK);
        await page.Locator(Reopen).WaitForAsync();
        await page.Locator(Reopen).PressAsync(Enter);
        var editor = page.GetByRole(AriaRole.Region, new()
        {
            Name = Create,
            Exact = true
        });
        var submit = editor.GetByRole(AriaRole.Button, new()
        {
            Name = Create,
            Exact = true
        });
        await CorrectNameAsync(page, submit);
        var response = await page.RunAndWaitForResponseAsync(() => submit.ClickAsync(),
            item => new Uri(item.Url).AbsolutePath == Collection && item.Request.Method == HttpMethod.Post.Method);
        Assert.Equal(allowed ? (int)HttpStatusCode.Created : (int)HttpStatusCode.Forbidden, response.Status);
        if (!allowed)
        {
            await page.GetByRole(AriaRole.Alert).Filter(new()
            {
                HasText = Denied
            }).WaitForAsync();
            // Back to roles reads the directory with the current grant. Finish that read before withdrawing it.
            await ObserveAsync(page, Cleared, HttpStatusCode.OK);
            await page.GetByRole(AriaRole.Table).WaitForAsync();
            return null;
        }
        return await FindCreatedAsync(page);
    }

    private const string Padded = " Reporting team", Description = "aria-describedby", Feedback = "role-name-help role-name-error";

    /// <summary>Checks the linked error remains while the name is invalid and focus stays in the corrected field.</summary>
    private static async Task CorrectNameAsync(IPage page, ILocator submit)
    {
        var field = page.GetByLabel(RoleName, new()
        {
            Exact = true
        });
        var error = page.GetByRole(AriaRole.Alert).Filter(new()
        {
            HasText = Invalid
        });
        await submit.PressAsync(Enter);
        await Assertions.Expect(field).ToBeFocusedAsync();
        await Assertions.Expect(field).ToHaveAttributeAsync(Description, Feedback);
        await field.FillAsync(Padded);
        await Assertions.Expect(error).ToBeVisibleAsync();
        await field.FillAsync(Sample);
        await Assertions.Expect(error).ToBeHiddenAsync();
        await Assertions.Expect(field).ToBeFocusedAsync();
    }

    /// <summary>Distinguish the directory action from the identically named submit control.</summary>
    private static async Task OpenEditorAsync(IPage page)
    {
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Create,
            Exact = true
        }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Create,
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Checks the creation receipt and looks up the custom role in the current directory.</summary>
    private static async Task<string> FindCreatedAsync(IPage page)
    {
        await page.GetByText(Created, new()
        {
            Exact = true
        }).WaitForAsync();
        // The receipt is visible before the automatic list refresh has finished.
        await page.Locator(Refreshed).WaitForAsync();
        await page.GetByLabel(Label, new()
        {
            Exact = true
        }).FillAsync(Sample);
        await ObserveAsync(page, Search, HttpStatusCode.OK);
        var row = page.GetByRole(AriaRole.Row).Filter(new()
        {
            Has = page.GetByRole(AriaRole.Cell, new()
            {
                Name = Sample,
                Exact = true
            })
        });
        await row.GetByRole(AriaRole.Cell, new()
        {
            Name = Custom,
            Exact = true
        }).WaitForAsync();
        return await row.GetByRole(AriaRole.Cell).Nth(1).InnerTextAsync();
    }

    /// <summary>Checks the active navigation item, mixed-case search and visible reserved-role label against a real response.</summary>
    internal static async Task RequireAsync(IPage page)
    {
        var link = page.GetByRole(AriaRole.Link, new()
        {
            Name = Roles,
            Exact = true
        });
        await link.ClickAsync();
        await page.GetByRole(AriaRole.Table).WaitForAsync();
        Assert.Equal(Page, await link.GetAttributeAsync(Current));
        Assert.Equal(1, await page.Locator(Active).CountAsync());
        await page.GetByLabel(Label, new()
        {
            Exact = true
        }).FillAsync(Prefix);
        await ObserveAsync(page, Search, HttpStatusCode.OK);
        var row = page.GetByRole(AriaRole.Row).Filter(new()
        {
            Has = page.GetByRole(AriaRole.Cell, new()
            {
                Name = Auditor,
                Exact = true
            })
        });
        await row.GetByRole(AriaRole.Cell, new()
        {
            Name = Reserved,
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Requires the browser to discard the last successful role page when the current grant is removed.</summary>
    internal static async Task RequireDeniedAsync(IPage page)
    {
        await ObserveAsync(page, Reload, HttpStatusCode.Forbidden);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Restricted,
            Exact = true
        }).WaitForAsync();
        Assert.Equal(0, await page.GetByRole(AriaRole.Table).CountAsync());
    }

    /// <summary>Waits for the actual same-origin directory read triggered by the selected action.</summary>
    private static async Task ObserveAsync(IPage page, string button, HttpStatusCode status)
    {
        var response = await page.RunAndWaitForResponseAsync(
            () => page.GetByRole(AriaRole.Button, new() { Name = button, Exact = true }).ClickAsync(),
            item => item.Request.Method == HttpMethod.Get.Method && new Uri(item.Url).AbsolutePath == Collection);
        Assert.Equal((int)status, response.Status);
    }
}
