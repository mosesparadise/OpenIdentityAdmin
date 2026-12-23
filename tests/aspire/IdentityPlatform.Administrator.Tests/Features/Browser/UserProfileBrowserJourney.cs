using System.Net;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the shipped ordinary-account forms using only the authenticated browser and same-origin BFF.</summary>
internal static class UserProfileBrowserJourney
{
    private const string UsernameLink = "a[href='#user-profile-userName']";
    private const string Collection = "/bff/api/v1/users";
    private const string Username = "Username";
    private const string Email = "Email address";
    private const string Create = "Create user";
    private const string Edit = "Edit ";
    private const string Save = "Save changes";
    private const string Prefix = "Username starts with";
    private const string SearchParameter = "search";
    private const string Created = "User created.";
    private const string Updated = "User updated.";
    private const string Restricted = "User editing is restricted";
    private const string Back = "Back to users";
    private const string InitialName = "profile-test-member";
    private const string SavedName = "profile-test-renamed";
    private const string DeniedName = "profile-test-denied";
    private const string SavedEmail = "profile-member@example.test";
    private const string Version = "etag";
    private const string Precondition = "if-match";
    private const string Manage = "Manage roles for ", RoleLabel = "Custom role ID", AddRole = "Assign role", Assigned = "Role assigned.";
    private const string AssignedList = "Assigned roles", Memberships = "/roles";
    private const string Cancel = "Cancel";
    private const string Enter = "Enter";

    /// <summary>Creates an ordinary user without email, adds its address while renaming it and verifies both persisted fields after reload.</summary>
    internal static async Task<string> RequireAsync(IPage page, string roleId, Func<IPage, Task>? presentation = null, Func<string, Task>? lockAccount = null, bool recovery = false)
    {
        var collection = new Uri(new Uri(page.Url), Collection).AbsoluteUri;
        await Button(page, Create).ClickAsync();
        await HeadingAsync(page, Create);
        if (presentation is not null)
        {
            await presentation(page);
        }
        await CorrectUsernameAsync(page);
        Assert.Equal(string.Empty, await Field(page, Email).InputValueAsync());
        var created = await SubmitAsync(page, Create, HttpMethod.Post, collection, HttpStatusCode.Created);
        var initialVersion = await created.HeaderValueAsync(Version);
        Assert.False(string.IsNullOrEmpty(initialVersion));
        await NoticeAsync(page, Created);
        var details = await OpenAsync(page, collection, InitialName);
        Assert.True(initialVersion == await details.HeaderValueAsync(Version));
        Assert.Equal(string.Empty, await Field(page, Email).InputValueAsync());
        if (presentation is not null)
        {
            await presentation(page);
        }
        await Field(page, Username).FillAsync(SavedName);
        await Field(page, Email).FillAsync(SavedEmail);
        var saved = await SubmitAsync(page, Save, HttpMethod.Put, details.Url, HttpStatusCode.OK);
        Assert.True(initialVersion == await saved.Request.HeaderValueAsync(Precondition));
        var savedVersion = await saved.HeaderValueAsync(Version);
        Assert.True(!string.IsNullOrEmpty(savedVersion) && savedVersion != initialVersion);
        await NoticeAsync(page, Updated);
        await page.ReloadAsync();
        var reloaded = await OpenAsync(page, collection, SavedName);
        Assert.True(details.Url == reloaded.Url);
        Assert.True(savedVersion == await reloaded.HeaderValueAsync(Version));
        Assert.Equal(SavedEmail, await Field(page, Email).InputValueAsync());
        await Button(page, Cancel).ClickAsync();
        await MembershipAsync(page, roleId, details.Url);
        await UnlockAsync(page, details.Url, presentation, lockAccount);
        if (recovery)
        {
            await RecoveryAsync(page, details.Url, presentation);
        }
        await DisableAsync(page, details.Url, presentation);
        await OpenAsync(page, collection, SavedName);
        return reloaded.Url;
    }

    /// <summary>Follows the keyboard error link and corrects the required name without a second focus jump.</summary>
    private static async Task CorrectUsernameAsync(IPage page)
    {
        var field = Field(page, Username);
        var summary = page.GetByRole(AriaRole.Alert);
        await field.PressAsync(Enter);
        await Assertions.Expect(summary).ToBeFocusedAsync();
        await summary.Locator(UsernameLink).PressAsync(Enter);
        await Assertions.Expect(field).ToBeFocusedAsync();
        await field.FillAsync(InitialName);
        await Assertions.Expect(summary).ToBeHiddenAsync();
        await Assertions.Expect(field).ToBeFocusedAsync();
    }

    private const string Unlock = "Unlock ", ConfirmUnlock = "Confirm unlock", CancelUnlock = "Cancel unlock";
    private const string UnlockPath = "/unlock", Cleared = "Sign-in lock cleared.", NoLock = "This account has no active sign-in lock.";

    /// <summary>Checks the read-only unlocked state and exercises keyboard cancellation and conditional unlock for a seeded lock.</summary>
    private static async Task UnlockAsync(IPage page, string url, Func<IPage, Task>? presentation, Func<string, Task>? lockAccount)
    {
        await SearchAsync(page, SavedName);
        var action = Button(page, Unlock + SavedName);
        if (lockAccount is not null)
        {
            await lockAccount(Uri.UnescapeDataString(new Uri(url).Segments[^1]));
            await action.PressAsync(Enter);
            await Button(page, ConfirmUnlock).WaitForAsync();
            if (presentation is not null)
            {
                await presentation(page);
            }
            await CancelAndRequireFocusAsync(page, CancelUnlock, action);
            var target = url + UnlockPath;
            var read = await page.RunAndWaitForResponseAsync(() => action.PressAsync(Enter),
                item => item.Url == target && item.Request.Method == HttpMethod.Get.Method);
            var result = await SubmitAsync(page, ConfirmUnlock, HttpMethod.Post, target, HttpStatusCode.OK);
            Assert.Equal(await read.HeaderValueAsync(Version), await result.Request.HeaderValueAsync(Precondition));
            await NoticeAsync(page, Cleared);
            await SearchAsync(page, SavedName);
        }
        await action.PressAsync(Enter);
        await page.GetByText(NoLock, new()
        {
            Exact = true
        }).WaitForAsync();
        Assert.Equal(0, await Button(page, ConfirmUnlock).CountAsync());
        await Button(page, Back).PressAsync(Enter);
    }

    /// <summary>Checks keyboard cancel, focus restoration, accessibility and the same-version acknowledgement in the real Users form.</summary>
    private static async Task RecoveryAsync(IPage page, string url, Func<IPage, Task>? presentation)
    {
        const string Action = "Request recovery for ", CancelRecovery = "Cancel recovery request", ConfirmRecovery = "Confirm recovery request";
        const string Suffix = "/recovery-requests", Received = "Recovery request received.";
        await SearchAsync(page, SavedName);
        var action = Button(page, Action + SavedName);
        await action.PressAsync(Enter);
        await Button(page, ConfirmRecovery).WaitForAsync();
        if (presentation is not null)
        {
            await presentation(page);
        }
        await CancelAndRequireFocusAsync(page, CancelRecovery, action);
        var target = url + Suffix;
        var review = await page.RunAndWaitForResponseAsync(() => action.PressAsync(Enter),
            response => response.Url == target && response.Request.Method == HttpMethod.Get.Method);
        var receipt = await SubmitAsync(page, ConfirmRecovery, HttpMethod.Post, target, HttpStatusCode.OK);
        Assert.Equal(await review.HeaderValueAsync(Version), await receipt.HeaderValueAsync(Version));
        await NoticeAsync(page, Received);
    }

    private const string Disable = "Disable ", DisableSuffix = "/disable", DisableHeading = "Disable account", CancelDisable = "Cancel disablement";
    private const string Reason = "Reason for disablement", Offboarding = "offboarding", ConfirmDisable = "Confirm disablement";
    private const string Disabled = "Disabled", DisableNotice = "Account disabled.";

    /// <summary>Cancels a reviewed disable, reopens it, submits one original version and checks the persisted directory state.</summary>
    private static async Task DisableAsync(IPage page, string url, Func<IPage, Task>? presentation)
    {
        await SearchAsync(page, SavedName);
        var target = url + DisableSuffix;
        var action = Button(page, Disable + SavedName);
        await action.PressAsync(Enter);
        await HeadingAsync(page, DisableHeading);
        await Field(page, Reason).SelectOptionAsync(Offboarding);
        if (presentation is not null)
        {
            await presentation(page);
        }
        await CancelAndRequireFocusAsync(page, CancelDisable, action);
        var read = await page.RunAndWaitForResponseAsync(() => action.PressAsync(Enter), item => item.Url == target && item.Request.Method == HttpMethod.Get.Method);
        await Field(page, Reason).SelectOptionAsync(Offboarding);
        var result = await SubmitAsync(page, ConfirmDisable, HttpMethod.Post, target, HttpStatusCode.OK);
        Assert.Equal(await read.HeaderValueAsync(Version), await result.Request.HeaderValueAsync(Precondition));
        await NoticeAsync(page, DisableNotice);
        await SearchAsync(page, SavedName);
        await page.GetByRole(AriaRole.Cell, new()
        {
            Name = Disabled,
            Exact = true
        }).WaitForAsync();
    }

    private const string Confirm = "Confirm removal", CancelRemoval = "Cancel removal", NoRoles = "No roles assigned.", Removal = "/removals";

    private const string MembershipError = "#membership-error", Description = "aria-describedby", MembershipFeedback = "membership-help membership-error";

    /// <summary>Rejects a duplicate role locally without retaining the success notice or submitting another assignment.</summary>
    private static async Task DuplicateRoleAsync(IPage page, string roleId, string target)
    {
        var posted = false;
        EventHandler<IRequest> observe = (_, request) => posted |= request.Method == HttpMethod.Post.Method && request.Url == target;
        page.Request += observe;
        try
        {
            var field = Field(page, RoleLabel);
            await field.FillAsync(roleId);
            await Button(page, AddRole).PressAsync(Enter);
            await Assertions.Expect(field).ToBeFocusedAsync();
            await Assertions.Expect(field).ToHaveAttributeAsync(Description, MembershipFeedback);
            await Assertions.Expect(page.Locator(MembershipError)).ToBeVisibleAsync();
            await Assertions.Expect(page.GetByText(Assigned)).ToBeHiddenAsync();
            Assert.False(posted);
        }
        finally { page.Request -= observe; }
    }

    /// <summary>Adds a role from the user's membership editor and rereads the persisted membership after navigating away.</summary>
    private static async Task MembershipAsync(IPage page, string roleId, string userUrl)
    {
        await SearchAsync(page, SavedName);
        await Button(page, Manage + SavedName).ClickAsync();
        await Field(page, RoleLabel).FillAsync(roleId);
        var response = await SubmitAsync(page, AddRole, HttpMethod.Post, userUrl + Memberships, HttpStatusCode.OK);
        Assert.False(string.IsNullOrEmpty(await response.Request.HeaderValueAsync(Precondition)));
        await page.GetByText(Assigned, new()
        {
            Exact = true
        }).WaitForAsync();
        await DuplicateRoleAsync(page, roleId, userUrl + Memberships);
        await Button(page, Back).ClickAsync();
        await Button(page, Manage + SavedName).ClickAsync();
        var row = page.GetByRole(AriaRole.List, new()
        {
            Name = AssignedList
        }).GetByRole(AriaRole.Listitem).Filter(new()
        {
            HasText = roleId
        });
        var remove = row.GetByRole(AriaRole.Button);
        await remove.PressAsync(Enter);
        await Assertions.Expect(Button(page, CancelRemoval)).ToBeFocusedAsync();
        await Button(page, CancelRemoval).PressAsync(Enter);
        await Assertions.Expect(remove).ToBeFocusedAsync();
        await remove.PressAsync(Enter);
        var removed = await SubmitAsync(page, Confirm, HttpMethod.Post, userUrl + Memberships + Removal, HttpStatusCode.OK);
        Assert.Equal(await response.HeaderValueAsync(Version), await removed.Request.HeaderValueAsync(Precondition));
        await page.GetByText(NoRoles, new()
        {
            Exact = true
        }).WaitForAsync();
        await Button(page, Back).ClickAsync();
        await Button(page, Manage + SavedName).ClickAsync();
        await page.GetByText(NoRoles, new()
        {
            Exact = true
        }).WaitForAsync();
        await Button(page, Back).ClickAsync();
    }

    /// <summary>Submits an already-open form after its actor loses write permission and observes the server's refusal and unchanged directory row.</summary>
    internal static async Task RequireDeniedAsync(IPage page, string item)
    {
        await Field(page, Username).FillAsync(DeniedName);
        await SubmitAsync(page, Save, HttpMethod.Put, item, HttpStatusCode.Forbidden);
        await HeadingAsync(page, Restricted);
        await Button(page, Back).ClickAsync();
        await SearchAsync(page, SavedName);
        await page.GetByRole(AriaRole.Cell, new()
        {
            Name = SavedName,
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Searches for the exact saved username and opens the profile through the returned row's accessible action.</summary>
    private static async Task<IResponse> OpenAsync(IPage page, string collection, string name)
    {
        await SearchAsync(page, name);
        var prefix = collection + '/';
        var response = await page.RunAndWaitForResponseAsync(
            () => Button(page, Edit + name).ClickAsync(),
            item => item.Request.Method == HttpMethod.Get.Method && item.Url.StartsWith(prefix, StringComparison.Ordinal) &&
                !item.Url[prefix.Length..].Contains('/'));
        Assert.Equal((int)HttpStatusCode.OK, response.Status);
        await Assertions.Expect(Field(page, Username)).ToHaveValueAsync(name);
        return response;
    }

    /// <summary>Uses the ordinary directory filter to find rows independently of page ordering and the previously active search.</summary>
    private static async Task SearchAsync(IPage page, string name)
    {
        await Button(page, Create).WaitForAsync();
        var filter = Field(page, Prefix);
        await filter.FillAsync(name);
        await Assertions.Expect(filter).ToHaveValueAsync(name);
        await RequireSearchAsync(page, name, () => filter.PressAsync(Enter));
    }

    /// <summary>Cancel triggers a fresh directory read. Observe that response and the new row before testing focus without moving it.</summary>
    private static async Task CancelAndRequireFocusAsync(IPage page, string cancel, ILocator action)
    {
        await RequireSearchAsync(page, SavedName, () => Button(page, cancel).PressAsync(Enter));
        await action.WaitForAsync();
        await Assertions.Expect(action).ToBeFocusedAsync();
    }

    /// <summary>Require the exact filtered GET for both an explicit search and a directory refresh after cancellation.</summary>
    private static async Task RequireSearchAsync(IPage page, string name, Func<Task> trigger)
    {
        var collection = new Uri(new Uri(page.Url), Collection).AbsoluteUri;
        var found = await page.RunAndWaitForResponseAsync(trigger, item =>
        {
            var address = new Uri(item.Url);
            return item.Request.Method == HttpMethod.Get.Method && address.GetLeftPart(UriPartial.Path) == collection &&
                System.Web.HttpUtility.ParseQueryString(address.Query)[SearchParameter] == name;
        });
        Assert.Equal((int)HttpStatusCode.OK, found.Status);
    }

    /// <summary>Submits with the keyboard and captures the real response for this exact same-origin resource and method.</summary>
    private static async Task<IResponse> SubmitAsync(IPage page, string action, HttpMethod method, string target, HttpStatusCode expected)
    {
        var response = await page.RunAndWaitForResponseAsync(() => Button(page, action).PressAsync(Enter),
            item => item.Request.Method == method.Method && item.Url == target);
        Assert.Equal((int)expected, response.Status);
        return response;
    }

    /// <summary>Locates a single labelled field through its accessible name.</summary>
    private static ILocator Field(IPage page, string name) => page.GetByLabel(name, new() { Exact = true });

    /// <summary>Locates an exact action in the current form or directory.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Waits for the visible title of the expected form or access decision.</summary>
    private static Task HeadingAsync(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true }).WaitForAsync();

    /// <summary>Waits for the interface to finish committing its result before continuing.</summary>
    private static Task NoticeAsync(IPage page, string name) => page.GetByText(name, new() { Exact = true }).WaitForAsync();
}
