using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.Playwright;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Redeems a UI-created public device registration through the native backchannel and a separate human browser.</summary>
internal static class ApplicationDeviceApprovalJourney
{
    private const string CodeInput = "#device-code";
    private const string Continue = "Continue";
    private const string Approve = "Allow sign-in";
    private const string Approved = "Device approved";
    private const string DisplayedCodes = "strong";
    private const int PollSeconds = 10;

    /// <summary>Requires pending authorization, fresh password/MFA and consent, validated signed tokens, UserInfo and single use for the saved client.</summary>
    internal static async Task RunAsync(BrowserHttpsFixture environment, ApplicationDetails registration)
    {
        var account = environment.Issuer.Account;
        var clock = account.Journey.Clock;
        using var device = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = environment.Profile.Issuer };
        var pair = await PublicDeviceProtocol.IssueAsync(device, OpenIddictConstants.Scopes.OpenId, registration.ClientId);
        clock.Now = clock.Now.AddSeconds(PollSeconds);
        await PublicDeviceProtocol.PollAsync(device, pair.Device, OpenIddictConstants.Errors.AuthorizationPending, registration.ClientId);
        await ApproveAsync(environment, registration, pair.User);
        clock.Now = clock.Now.AddSeconds(PollSeconds);
        var tokens = await PublicDeviceProtocol.PollAsync(device, pair.Device, null, registration.ClientId);
        await PublicDeviceProtocol.RequireTokensAsync(clock, device, tokens!.Value, registration.ClientId, account.ActorId, disclosure: false);
        clock.Now = clock.Now.AddSeconds(PollSeconds);
        await PublicDeviceProtocol.PollAsync(device, pair.Device, OpenIddictConstants.Errors.InvalidGrant, registration.ClientId);
    }

    /// <summary>Checks the client, display name and device code on the consent page before approving the specific request.</summary>
    private static async Task ApproveAsync(BrowserHttpsFixture environment, ApplicationDetails registration, string userCode)
    {
        var journey = environment.Issuer.Account.Journey;
        await using var human = await BrowserSession.CreateAsync();
        var page = await human.Context.NewPageAsync();
        await page.GotoAsync(new Uri(environment.Profile.Issuer, PublicDeviceProtocol.VerificationPath).AbsoluteUri);
        await page.Locator(CodeInput).FillAsync(userCode);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Continue,
            Exact = true
        }).ClickAsync();
        await ManagedBrowserJourney.CredentialsAsync(page, environment.Profile.Issuer, journey.Lease.Username, journey.Lease.Password,
            () => IssuerContinuationProviderFixture.PrepareStableCodeAsync(journey));
        await page.GetByText(registration.ClientId, new()
        {
            Exact = true
        }).WaitForAsync();
        await page.GetByText(registration.DisplayName!, new()
        {
            Exact = true
        }).WaitForAsync();
        var displayed = await page.Locator(DisplayedCodes).AllTextContentsAsync();
        var matchesDevice = displayed.Contains(userCode, StringComparer.Ordinal);
        Assert.True(matchesDevice);
        await page.GetByRole(AriaRole.Button, new()
        {
            Name = Approve,
            Exact = true
        }).ClickAsync();
        await page.GetByRole(AriaRole.Heading, new()
        {
            Name = Approved,
            Exact = true
        }).WaitForAsync();
    }
}
