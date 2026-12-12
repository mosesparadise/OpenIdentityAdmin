using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Fixtures;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AuthenticatorEvidence;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Reads actual HTTPS forms and exercises ordinary app prerequisites without recording any proof.</summary>
internal sealed class PasskeyJourney(BrowserHttpsFixture host) : IDisposable
{
    internal const string Login = "/account/passkey", Settings = "/account/passkeys", Device = "Credential";
    internal const string Remove = "Remove", Changed = "Your passkey settings have changed.";
    internal const string Denied = "verify this passkey.", Failed = "save your passkey settings.";
    private const string PasskeyCookie = "__Host-ordinary-passkey", FormCookie = "__Host-pilot-antiforgery";
    private readonly HashSet<string> used = new(StringComparer.Ordinal);
    internal string Seed { get; private set; } = string.Empty;
    internal string Subject { get; private set; } = string.Empty;
    internal OrdinarySessionBrowser Browser { get; } = new(host.Profile.Issuer, host.Profile.Issuer);

    /// <summary>Creates a password holder, enrolls an app and finishes the ordinary two-step login.</summary>
    internal async Task PrepareAsync()
    {
        Subject = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        await Browser.SignInAsync(Owner, Credential);
        await Browser.RequireRedirectAsync(Settings, OrdinarySessionBrowser.Home);
        var (seed, form) = await SetupAsync(Browser, Manage);
        Seed = seed;
        used.Add(form[Code]);
        await ChangeAsync(Browser, Manage, form);
        Assert.True(await FinishAsync(Browser, await BeginAsync(Browser), await NextAsync()));
    }

    /// <summary>Uses each synthetic app step at most once in the current acceptance window.</summary>
    internal async Task<string> NextAsync()
    {
        await FactorOracle.PrepareUnusedCodeAsync(Seed, used, Token, validAfterRollover: true);
        var fresh = FactorOracle.AvailableCode(Seed, used, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), validAfterRollover: true);
        Assert.NotNull(fresh);
        used.Add(fresh);
        return fresh;
    }

    /// <summary>Obtains native setup options, a protected form and a fresh independent authenticator proof.</summary>
    internal async Task<Dictionary<string, string>> FormAsync(PasskeyDevice? device, bool verified = true)
    {
        var html = await Browser.SetupAsync(Settings);
        return new()
        {
            [OrdinarySessionBrowser.Proof] = IssuerEnvironment.InputValue(html, OrdinarySessionBrowser.Proof),
            [Ticket] = IssuerEnvironment.InputValue(html, Ticket),
            [Password] = Credential,
            [Code] = await NextAsync(),
            [device is null ? Remove : Device] = device?.Register(html, verified) ?? Remove
        };
    }

    /// <summary>Requires the generic failure or explicit post-commit result, without reflecting credential contents.</summary>
    internal async Task SaveAsync(Dictionary<string, string> form, bool accepted = true)
    {
        using var response = await Browser.PostAsync(Settings, form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, accepted ? Changed : Failed));
        if (accepted)
        {
            await Browser.RequireAnonymousAsync();
        }
    }

    /// <summary>Uses the pending challenge from this browser to produce one signed device response.</summary>
    internal async Task<Dictionary<string, string>> AssertionAsync(Func<string, string> sign)
    {
        var html = await Browser.SetupAsync(Login);
        return new()
        {
            [OrdinarySessionBrowser.Proof] = IssuerEnvironment.InputValue(html, OrdinarySessionBrowser.Proof),
            [Device] = sign(html)
        };
    }

    /// <summary>Accepts only an ordinary account redirect or the generic denial on the same fixed page.</summary>
    internal static async Task<bool> SubmitAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields)
    {
        using var result = await browser.PostAsync(Login, fields);
        if (result.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.Equal(OrdinarySessionBrowser.Home, result.Headers.Location?.OriginalString);
            return true;
        }
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(result, Denied));
        return false;
    }

    /// <summary>Checks a fresh login with a particular device and no username, password or app code.</summary>
    internal async Task LoginAsync(PasskeyDevice device, bool accepted = true)
    {
        var fields = await AssertionAsync(html => device.AssertCredential(html));
        Assert.Equal(accepted, await SubmitAsync(Browser, fields));
        if (accepted)
        {
            await Browser.RequireHomeAsync(Owner);
        }
    }

    /// <summary>Copies only the two browser-bound challenge cookies for independent issuer replay checks.</summary>
    internal OrdinarySessionBrowser Copy(Uri endpoint) => Browser.CopyCookies(endpoint, PasskeyCookie, FormCookie);

    /// <summary>Discards the test browser and all private state.</summary>
    public void Dispose() => Browser.Dispose();
}
