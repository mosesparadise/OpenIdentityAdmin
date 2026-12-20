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
        Assert.Contains("for=\"code\">Authenticator code", html, StringComparison.Ordinal);
        Assert.Contains("aria-describedby=\"code-help\"", html, StringComparison.Ordinal);
        Assert.Contains("id=\"code-help\" class=\"footnote\">Enter the six digits from your authenticator. Pasting is supported.", html, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"one-time-code\"", html, StringComparison.Ordinal);
        Assert.Contains(">Verify authenticator ", html, StringComparison.Ordinal);
    }
}
