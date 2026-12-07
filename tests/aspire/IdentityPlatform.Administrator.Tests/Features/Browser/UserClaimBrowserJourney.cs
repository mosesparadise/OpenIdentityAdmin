using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Reviews and cancels claims in the visible editor while an independent conditional HTTP assignment changes its original version.</summary>
internal static class UserClaimBrowserJourney
{
    private const string Manage = "Manage claims for ", Heading = "User claims", Type = "Claim type", Value = "Claim value";
    private const string Review = "Review assignment", Cancel = "Cancel assignment", Confirm = "Confirm assignment", Enter = "Enter";
    private const string Back = "Back to users", Reload = "Reload claims", Assigned = "Claim assigned.", List = "Assigned claims";
    private const string Changed = "The account or claim catalogue has changed. Reload claims and review the assignment again.";
    private const string Separator = "/", IfMatch = "if-match", ETag = "etag";

    /// <summary>Confirms cancellation restores focus and an independently changed account requires another read before submitting.</summary>
    internal static async Task RequireAsync(IPage page, string name, string id, Func<IPage, Task> search, Func<IPage, Task> presentation)
    {
        var directory = page.Url;
        var target = new Uri(new Uri(directory), UserDirectoryData.BrowserCollection + Separator + Uri.EscapeDataString(id) + UserClaimWire.Suffix).AbsoluteUri;
        await OpenAsync(page, name, search);
        await SelectAsync(page, UserClaimWire.Support);
        await Assertions.Expect(Button(page, Cancel)).ToBeFocusedAsync();
        await Button(page, Cancel).PressAsync(Enter);
        await Assertions.Expect(Button(page, Review)).ToBeFocusedAsync();
        await Button(page, Review).PressAsync(Enter);
        await presentation(page);
        await ConcurrentChangeAsync(page, target);
        await SubmitAsync(page, target, HttpStatusCode.PreconditionFailed);
        await page.GetByText(Changed, new()
        {
            Exact = true
        }).WaitForAsync();
        await Button(page, Reload).PressAsync(Enter);
        await AssignedList(page).GetByText(UserClaimWire.Operations, new()
        {
            Exact = false
        }).WaitForAsync();
        await SelectAsync(page, UserClaimWire.Support);
        await SubmitAsync(page, target, HttpStatusCode.OK);
        await page.GetByText(Assigned, new()
        {
            Exact = true
        }).WaitForAsync();
        await AssignedList(page).GetByText(UserClaimWire.Support, new()
        {
            Exact = false
        }).WaitForAsync();
        await Button(page, Back).PressAsync(Enter);
        await Assertions.Expect(Button(page, Manage + name)).ToBeFocusedAsync();
    }

    /// <summary>Submits a second same-origin change with the real browser cookies while the operator's original review stays visible.</summary>
    private static async Task ConcurrentChangeAsync(IPage page, string url)
    {
        const string ProofPath = "/claims/antiforgery/token";
        const string CompetingAssignment = """
            async ({ url, proofPath, type, value }) => {
                const review = await fetch(url, { cache: "no-store" });
                if (!review.ok) return review.status;
                const proof = await fetch(proofPath, { cache: "no-store" });
                if (!proof.ok) return proof.status;
                const { requestToken } = await proof.json();
                const response = await fetch(url, {
                    method: "POST",
                    headers: {
                        "Content-Type": "application/json",
                        "If-Match": review.headers.get("ETag"),
                        "X-CSRF-TOKEN": requestToken
                    },
                    body: JSON.stringify({ type, value })
                });
                return response.status;
            }
            """;
        var status = await page.EvaluateAsync<int>(CompetingAssignment, new
        {
            url,
            proofPath = UserDirectoryData.BrowserCollection + ProofPath,
            type = UserClaimWire.Department,
            value = UserClaimWire.Operations
        });
        Assert.Equal((int)HttpStatusCode.OK, status);
    }

    /// <summary>Uses the labelled directory search then enters the target editor through its native keyboard action.</summary>
    private static async Task OpenAsync(IPage page, string name, Func<IPage, Task> search)
    {
        await search(page);
        await Button(page, Manage + name).PressAsync(Enter);
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Heading,
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Selects two configured values without supplying a free-form claim name or value.</summary>
    private static async Task SelectAsync(IPage page, string value)
    {
        await page.GetByLabel(Type, new()
        {
            Exact = true
        }).SelectOptionAsync(UserClaimWire.Department);
        await page.GetByLabel(Value, new()
        {
            Exact = true
        }).SelectOptionAsync(value);
        await Button(page, Review).PressAsync(Enter);
    }

    /// <summary>Checks actual HTTP status and presence of the browser's conditional write and successful server validator.</summary>
    private static async Task SubmitAsync(IPage page, string url, HttpStatusCode expected)
    {
        var response = await page.RunAndWaitForResponseAsync(() => Button(page, Confirm).PressAsync(Enter),
            item => item.Url == url && item.Request.Method == HttpMethod.Post.Method);
        Assert.Equal((int)expected, response.Status);
        Assert.False(string.IsNullOrEmpty(await response.Request.HeaderValueAsync(IfMatch)));
        if (expected == HttpStatusCode.OK)
        {
            Assert.False(string.IsNullOrEmpty(await response.HeaderValueAsync(ETag)));
        }
    }

    /// <summary>Locates the enabled action by the exact accessible name visible to the operator.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Restricts value assertions to persisted assignments, apart from the available options.</summary>
    private static ILocator AssignedList(IPage page) => page.GetByRole(AriaRole.List, new() { Name = List, Exact = true });
}
