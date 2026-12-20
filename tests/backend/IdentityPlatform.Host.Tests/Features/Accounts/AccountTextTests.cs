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
}
