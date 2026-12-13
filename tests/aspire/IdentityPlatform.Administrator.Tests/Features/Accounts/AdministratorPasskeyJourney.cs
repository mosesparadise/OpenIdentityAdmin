using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using static IdentityPlatform.Administrator.Tests.Fixtures.AdministratorJourney;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Uses the actual standalone administrator pages and an independent native-window OTP oracle.</summary>
internal sealed class AdministratorPasskeyJourney(BrowserHttpsFixture host) : IDisposable
{
    internal const string Entry = "/account/administrator/passkey", Manage = "/account/administrator/security/passkeys";
    internal const string Device = "Credential", Remove = "Remove", Ticket = "Ticket", Password = "Password";
    internal const string ChallengeCookie = "__Host-administrator-passkey";
    private const string Username = "Username", SetupKey = "setup-key";
    private JourneyScenario Account => host.Issuer.Account.Journey;
    internal OrdinarySessionBrowser Browser { get; } = new(host.Profile.Issuer, host.Profile.Issuer);

    /// <summary>Completes the administrator password and app login with actual antiforgery and browser correlation.</summary>
    internal async Task ManualAsync()
    {
        using var response = await StepAsync(Login);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(AdministratorJourney.Security, response.Headers.Location!.OriginalString);
    }

    /// <summary>Confirms a fresh app or regenerates codes through the real session-bound reauthentication flow.</summary>
    internal async Task RotateAsync(bool replace)
    {
        const string Regeneration = "/account/administrator/security/recovery-codes", Replacement = "/account/administrator/security/replacement";
        using var result = await StepAsync(replace ? Replacement : Regeneration);
        if (replace)
        {
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
            var location = result.Headers.Location!;
            var html = await Browser.SetupAsync(location.OriginalString);
            var seed = Input(html, SetupKey, byId: true);
            using var confirmed = await ConfirmAsync(html, location, FactorOracle.Code(seed, DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
    }

    /// <summary>Admits the restricted password step and follows only the exact local verification path.</summary>
    private async Task<HttpResponseMessage> StepAsync(string path)
    {
        var form = await Browser.FormAsync(path);
        form.Add(Username, Account.Lease.Username);
        form.Add(Password, Account.Lease.Password);
        using var response = await Browser.PostAsync(path, form);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.False(location.IsAbsoluteUri);
        var html = await Browser.SetupAsync(location.OriginalString);
        return await ConfirmAsync(html, location, await IssuerContinuationProviderFixture.PrepareStableCodeAsync(Account));
    }

    /// <summary>Submits only the bound verification fields to the query-free target.</summary>
    private Task<HttpResponseMessage> ConfirmAsync(string html, Uri location, string code) =>
        Browser.PostAsync(new Uri(host.Profile.Issuer, location).AbsolutePath, new()
        {
            [Antiforgery] = Input(html, Antiforgery),
            [Interaction] = Input(html, Interaction),
            [CodeField] = code
        });

    /// <summary>Requests a new protected credential-management challenge with an unused app code.</summary>
    internal async Task<Dictionary<string, string>> ChangeAsync(PasskeyDevice? device, bool verified = true)
    {
        var html = await Browser.SetupAsync(Manage);
        return new()
        {
            [Antiforgery] = Input(html, Antiforgery),
            [Ticket] = Input(html, Ticket),
            [Password] = Account.Lease.Password,
            [CodeField] = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(Account),
            [device is null ? Remove : Device] = device?.Register(html, verified) ?? Remove
        };
    }

    /// <summary>Asserts publication only after commit. Keeps all submitted credentials in memory.</summary>
    internal async Task SaveAsync(Dictionary<string, string> form, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await Browser.PostAsync(Manage, form);
        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.OK)
        {
            Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, PasskeyJourney.Changed));
            await Browser.RequireStatusAsync(AdministratorJourney.Security, HttpStatusCode.Unauthorized);
        }
    }

    /// <summary>Signs the actual browser challenge without a password or username.</summary>
    internal async Task<Dictionary<string, string>> AssertionAsync(Func<string, string> sign)
    {
        var html = await Browser.SetupAsync(Entry);
        return new()
        {
            [Antiforgery] = Input(html, Antiforgery),
            [Device] = sign(html)
        };
    }

    /// <summary>Checks only the fixed account destination or a generic denial.</summary>
    internal static async Task<bool> SubmitAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields)
    {
        using var response = await browser.PostAsync(Entry, fields);
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.Equal(AdministratorJourney.Security, response.Headers.Location!.OriginalString);
            return true;
        }
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        return false;
    }

    /// <summary>Tests the user-visible status after actual device verification.</summary>
    internal async Task LoginAsync(PasskeyDevice device, bool accepted = true)
    {
        Assert.Equal(accepted, await SubmitAsync(Browser, await AssertionAsync(html => device.AssertCredential(html))));
        if (accepted)
        {
            const string Verified = "Passkey verified", PasswordLabel = "Password verified";
            var html = await Browser.SetupAsync(AdministratorJourney.Security);
            Assert.True(html.Contains(Verified, StringComparison.Ordinal));
            Assert.False(html.Contains(PasswordLabel, StringComparison.Ordinal));
        }
    }

    /// <summary>Discards all temporary form and cookie state.</summary>
    public void Dispose() => Browser.Dispose();
}
