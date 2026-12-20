using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Check neutral resources on real Razor hosts, including the pilot-only composition.</summary>
public sealed class AccountTextTests
{
    private const string Pilot = "/account/login", Administrator = "/account/administrator/login";

    /// <summary>Require both rendered text and a localizer hit. A key displayed as fallback is a failure.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Given_AccountHost_When_RenderingLayout_Then_ResolveNeutralEnglish(bool pilot, bool administrator)
    {
        const string skip = "Skip";
        await using var host = await AccountHost.StartAsync(pilot, administrator);
        var text = host.Services.GetRequiredService<IStringLocalizer<AccountText>>();
        Assert.False(text[skip].ResourceNotFound);
        Assert.Equal("Skip to main content", text[skip].Value);
        using var page = await host.Client.GetAsync(pilot ? Pilot : Administrator, TestContext.Current.CancellationToken);
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Skip to main content", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Theme\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"system\">System", html, StringComparison.Ordinal);
        if (administrator)
        {
            Assert.Contains("Continue securely with your password and authenticator.", html, StringComparison.Ordinal);
            Assert.Contains("href=\"/account/administrator/recovery\">Use a recovery code", html, StringComparison.Ordinal);
            Assert.Contains("data-hide-label=\"Hide password\"", html, StringComparison.Ordinal);
            Assert.Contains(">Show password</button>", html, StringComparison.Ordinal);
            Assert.Contains("autocomplete=\"current-password\"", html, StringComparison.Ordinal);
        }
    }

    /// <summary>Keep the localized challenge bound to the real code input and its description.</summary>
    [Fact]
    public async Task Given_Interaction_When_RenderingChallenge_Then_KeepTheAccessibleCodeContract()
    {
        const string challenge = "/account/administrator/mfa?Interaction=AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
        await using var host = await AccountHost.StartAsync(false, true);
        var html = await host.Client.GetStringAsync(challenge, TestContext.Current.CancellationToken);
        Assert.Contains("id=\"heading\">Verify your authenticator", html, StringComparison.Ordinal);
        Assert.Contains("for=\"code\">Authenticator code", html, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"code-help\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"code-help\" class=\"footnote\">Enter the six digits from your authenticator. Pasting is supported.", html, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"one-time-code\"", html, StringComparison.Ordinal);
        Assert.Contains(">Verify authenticator ", html, StringComparison.Ordinal);
    }

    /// <summary>Require application prompts and a single generic failure independent of any account identifier.</summary>
    [Fact]
    public async Task Given_ApplicationSignIn_When_ResolvingResources_Then_PreserveGenericFailureAndRestartGuidance()
    {
        const string signIn = "ApplicationSignIn", verify = "ApplicationVerification", denied = "Denied", restart = "RestartApplication";
        await using var host = await AccountHost.StartAsync(false, true);
        var text = host.Services.GetRequiredService<IStringLocalizer<AccountText>>();
        Assert.Equal("Administrator application sign in", text[signIn].Value);
        Assert.Equal("Verify this administrator sign-in", text[verify].Value);
        Assert.Equal("Unable to complete this request. Check your details or start again.", text[denied].Value);
        Assert.Equal("If this sign-in cannot continue, return to your application and start again.", text[restart].Value);
    }

    /// <summary>Require the password entry state and neutral guidance before any secret is issued.</summary>
    [Fact]
    public async Task Given_InitialEnrollment_When_Rendered_Then_OfferSignInWithoutSetupSecrets()
    {
        const string enrollment = "/account/administrator/enrollment", once = "Once", list = "RecoveryList";
        await using var host = await AccountHost.StartAsync(false, true);
        var html = await host.Client.GetStringAsync(enrollment, TestContext.Current.CancellationToken);
        Assert.Contains("id=\"heading\">Set up administrator access", html, StringComparison.Ordinal);
        Assert.Contains("Already enrolled? <a href=\"/account/administrator/login\">Sign in", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-account-secret", html, StringComparison.Ordinal);
        var text = host.Services.GetRequiredService<IStringLocalizer<AccountText>>();
        Assert.Equal("Single-use recovery codes", text[list].Value);
        Assert.Contains("These codes are shown only once.", text[once].Value, StringComparison.Ordinal);
    }

    /// <summary>Neither pilot entry point may offer a continuation without a bound interaction.</summary>
    [Theory]
    [InlineData(Pilot)]
    [InlineData("/account/complete")]
    public async Task Given_UnavailablePilotInteraction_When_Rendered_Then_OfferOnlyRestart(string path)
    {
        await using var host = await AccountHost.StartAsync(true, false);
        using var response = await host.Client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("id=\"heading\">Start a new sign-in", html, StringComparison.Ordinal);
        Assert.Contains("Return to your application and start again.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"continue-link\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"login-form\"", html, StringComparison.Ordinal);
    }
}
