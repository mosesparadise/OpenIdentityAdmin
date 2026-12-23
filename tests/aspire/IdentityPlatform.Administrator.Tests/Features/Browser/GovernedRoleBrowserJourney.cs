using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the hosted Roles editor, actual issuer form and cross-origin credential boundary on a genuinely authenticated browser.</summary>
internal static class GovernedRoleBrowserJourney
{
    private const string Description = "aria-describedby", ReviewContext = "review-permission permission-target permission-effect";
    private const string Effect = "#permission-effect", Pending = "Grants stay unchanged until you confirm at the issuer.";
    private const string RoleTarget = "#permission-target", Editor = "#permissions-heading", Error = "permission-error", Choice = "#role-permission";
    private const string Roles = "Roles", Manage = "Manage permissions for Auditor", Permission = "Permission", Grant = "audit.read";
    private const string Back = "Back to roles", Href = "href";
    private const string Review = "Review change", CancelReview = "Cancel review", Continue = "Continue to issuer", Enter = "Enter";
    private const string Remove = "Remove audit.read from Auditor?", Restore = "Restore audit.read to Auditor?";
    private const string RemoveDirection = "Remove permission";
    private const string IssuerReview = "Review role permission change", Cancel = "Cancel request", Confirm = "Confirm change";
    private const string Cancelled = "Request cancelled", Confirmed = "Request confirmed", Return = "Return to Roles", RolesPath = "/roles";
    private const string Stale = "The role permissions changed. Reload and review the current grants.", Reload = "Reload permissions";
    private const string Password = "Password", Authenticator = "Authenticator code";

    /// <summary>Checks keyboard review, a stale role version, cancellation, fixed return navigation, confirmation and a new role read.</summary>
    internal static async Task RequireAsync(BrowserHttpsFixture environment, IPage page)
    {
        await page.GetByRole(AriaRole.Link, new()
        {
            Name = Roles,
            Exact = true
        }).PressAsync(Enter);
        await Button(page, Manage).PressAsync(Enter);
        await ReviewAsync(page, Remove);
        await Assertions.Expect(Button(page, CancelReview)).ToBeFocusedAsync();
        await Button(page, CancelReview).PressAsync(Enter);
        await Assertions.Expect(Button(page, Review)).ToBeFocusedAsync();
        await Button(page, Review).PressAsync(Enter);
        await StaleAsync(environment, page);
        await ReviewAsync(page, Remove);
        await VisitIssuerAsync(environment, page);
        await Button(page, Cancel).PressAsync(Enter);
        await ReturnAsync(environment, page, Cancelled);
        await Button(page, Manage).PressAsync(Enter);
        await ReviewAsync(page, Remove);
        await VisitIssuerAsync(environment, page);
        await ConfirmAsync(environment, page);
        await ReturnAsync(environment, page, Confirmed);
        await Button(page, Manage).PressAsync(Enter);
        await ReviewAsync(page, Restore);
        await Button(page, CancelReview).PressAsync(Enter);
        await Button(page, Back).PressAsync(Enter);
        await Assertions.Expect(Button(page, Manage)).ToBeFocusedAsync();
    }

    /// <summary>Changes the native review version separately and observes the original browser PUT and its required fresh read.</summary>
    private static async Task StaleAsync(BrowserHttpsFixture environment, IPage page)
    {
        await using var scope = environment.Issuer.Account.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var role = await db.Roles.SingleAsync(row => row.Name == GrantCases.Auditor, TestContext.Current.CancellationToken);
        await Assertions.Expect(page.Locator(RoleTarget)).ToContainTextAsync(role.Id);
        role.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var response = await page.RunAndWaitForResponseAsync(() => Button(page, Continue).PressAsync(Enter),
            item => item.Request.Method == HttpMethod.Put.Method && new Uri(item.Url).AbsolutePath.EndsWith(GovernedRoleWire.Suffix, StringComparison.Ordinal));
        Assert.Equal((int)HttpStatusCode.PreconditionFailed, response.Status);
        await page.GetByText(Stale, new()
        {
            Exact = true
        }).WaitForAsync();
        await Assertions.Expect(Button(page, Continue)).ToHaveCountAsync(0);
        await Assertions.Expect(page.Locator(Editor)).ToBeFocusedAsync();
        await Assertions.Expect(page.Locator(Editor)).ToHaveAttributeAsync(Description, Error);
        await Button(page, Reload).PressAsync(Enter);
        await Assertions.Expect(page.Locator(Choice)).ToHaveValueAsync(string.Empty);
        await Assertions.Expect(Button(page, Review)).ToBeDisabledAsync();
    }

    /// <summary>Checks the immutable action summary before leaving the management origin.</summary>
    private static async Task ReviewAsync(IPage page, string heading)
    {
        await page.GetByLabel(Permission, new()
        {
            Exact = true
        }).SelectOptionAsync(Grant);
        await Button(page, Review).PressAsync(Enter);
        await Heading(page, heading).WaitForAsync();
        await Assertions.Expect(Button(page, Continue)).ToHaveAttributeAsync(Description, ReviewContext);
        await Assertions.Expect(page.Locator(Effect)).ToContainTextAsync(Pending);
    }

    /// <summary>Requires the issuer's configured origin and fixed confirmation path before interacting with credentials.</summary>
    private static async Task VisitIssuerAsync(BrowserHttpsFixture environment, IPage page)
    {
        await Button(page, Continue).PressAsync(Enter);
        await Heading(page, IssuerReview).WaitForAsync();
        var location = new Uri(page.Url);
        Assert.True(location.GetLeftPart(UriPartial.Authority) == environment.Profile.Issuer.GetLeftPart(UriPartial.Authority) &&
            location.AbsolutePath == GovernedRoleWire.ConfirmPath);
        var description = page.GetByRole(AriaRole.Main);
        await description.GetByText(GrantCases.Auditor, new()
        {
            Exact = true
        }).WaitForAsync();
        await description.GetByText(Grant, new()
        {
            Exact = true
        }).WaitForAsync();
        await description.GetByText(RemoveDirection, new()
        {
            Exact = true
        }).WaitForAsync();
    }

    /// <summary>Observes actual credential field destinations without logging their values, the private selector, form HTML or cookies.</summary>
    private static async Task ConfirmAsync(BrowserHttpsFixture environment, IPage page)
    {
        var issuer = new Uri(environment.Profile.Issuer, GovernedRoleWire.ConfirmPath);
        var account = environment.Issuer.Account;
        var code = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(account.Journey);
        var unexpected = false;
        var credentialPosts = 0;
        // Count credential-bearing submissions and flag any recipient other than the configured issuer form.
        void Observe(object? sender, IRequest request)
        {
            if (request.PostData is not { } body)
            {
                return;
            }
            var fields = QueryHelpers.ParseQuery(body);
            if (fields.ContainsKey(GovernedRoleWire.Password) || fields.ContainsKey(GovernedRoleWire.Code))
            {
                credentialPosts++;
                unexpected |= request.Method != HttpMethod.Post.Method || request.Url != issuer.AbsoluteUri;
            }
            if (request.Url != issuer.AbsoluteUri)
            {
                unexpected |= body.Contains(code, StringComparison.Ordinal) || body.Contains(account.Password, StringComparison.Ordinal);
            }
        }
        page.Request += Observe;
        try
        {
            await page.GetByLabel(Password, new()
            {
                Exact = true
            }).FillAsync(account.Password);
            await page.GetByLabel(Authenticator, new()
            {
                Exact = true
            }).FillAsync(code);
            await Button(page, Confirm).PressAsync(Enter);
            await Heading(page, Confirmed).WaitForAsync();
        }
        finally { page.Request -= Observe; }
        Assert.Equal(1, credentialPosts);
        Assert.False(unexpected);
    }

    /// <summary>Requires the terminal issuer result and a fixed workspace return URL before reopening authoritative management data.</summary>
    private static async Task ReturnAsync(BrowserHttpsFixture environment, IPage page, string result)
    {
        await Heading(page, result).WaitForAsync();
        var link = page.GetByRole(AriaRole.Link, new()
        {
            Name = Return,
            Exact = true
        });
        var target = new Uri(environment.Profile.ClientUri, RolesPath);
        Assert.True(await link.GetAttributeAsync(Href) == target.AbsoluteUri);
        await link.PressAsync(Enter);
        await Button(page, Manage).WaitForAsync();
        Assert.True(page.Url == target.AbsoluteUri);
    }

    /// <summary>Locates a keyboard action using its exact rendered accessible name.</summary>
    private static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    /// <summary>Locates the operator-visible operation or result heading.</summary>
    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });
}
