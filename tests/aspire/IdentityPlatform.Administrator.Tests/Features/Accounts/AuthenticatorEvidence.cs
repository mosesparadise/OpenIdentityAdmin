using System.Net;
using System.Text.RegularExpressions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Issuer.Tests.Fixtures;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Uses the real issuer forms and an independent RFC 6238 oracle without emitting private form contents.</summary>
internal static class AuthenticatorEvidence
{
    internal const string Owner = "ordinary.totp", Credential = OrdinarySessionAdmissionTests.Password;
    internal const string Manage = "/account/authenticator", Verify = "/account/verify", Recover = "/account/recover-authenticator";
    internal const string Codes = "/account/recovery-codes", Challenge = "__Host-ordinary-challenge";
    internal const string Password = "Password", Username = "Username", Ticket = "Ticket", Code = "Code", Proof = "Proof";
    internal const int Count = 10;
    private const string Save = "Save your recovery codes", Invalid = "We couldn’t save your changes.";
    private const string KeyPattern = "id=\"setup-key\" value=\"([A-Z2-7]+)\"", BackupPattern = "<code>([0-9A-F]{32})</code>";
    internal static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Selects a distinct native-window value without relying on sleeps between consecutive proof steps.</summary>
    internal static string Fresh(string seed, params string[] used)
    {
        const int Start = -1, Available = 4;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return Enumerable.Range(Start, Available).Select(offset => FactorOracle.Code(seed, now + offset * FactorOracle.StepSeconds))
            .First(code => !used.Contains(code, StringComparer.Ordinal));
    }

    /// <summary>Captures the real session-bound setup envelope and independently proves the new seed.</summary>
    internal static async Task<(string Seed, Dictionary<string, string> Form)> SetupAsync(OrdinarySessionBrowser browser, string path)
    {
        var html = await browser.SetupAsync(path);
        var fields = new Dictionary<string, string>
        {
            [OrdinarySessionBrowser.Proof] = IssuerEnvironment.InputValue(html, OrdinarySessionBrowser.Proof),
            [Ticket] = IssuerEnvironment.InputValue(html, Ticket)
        };
        if (path != Recover)
        {
            fields[Password] = Credential;
        }
        var seed = Regex.Match(html, KeyPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)).Groups[1].Value;
        Assert.Equal(path == Codes, string.IsNullOrEmpty(seed));
        if (path != Codes)
        {
            fields[Code] = Fresh(seed);
        }
        return (seed, fields);
    }

    /// <summary>Checks one-time disclosure and rejects unexpected private output on failed changes.</summary>
    internal static async Task<string[]> ChangeAsync(OrdinarySessionBrowser browser, string path, Dictionary<string, string> form,
        bool success = true)
    {
        using var response = await browser.PostAsync(path, form);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, success ? Save : Invalid));
        var html = await response.Content.ReadAsStringAsync(Token);
        if (path == Recover && !success)
        {
            Assert.False(Regex.IsMatch(html, KeyPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));
            Assert.False(html.Contains(form[Ticket], StringComparison.Ordinal));
        }
        var codes = Regex.Matches(html, BackupPattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)).Select(match => match.Groups[1].Value).ToArray();
        Assert.Equal(success ? Count : 0, codes.Length);
        Assert.Equal(codes.Length, codes.Distinct().Count());
        return codes;
    }

    /// <summary>Requires a partial authentication cookie and no account access after the password step.</summary>
    internal static async Task<Dictionary<string, string>> BeginAsync(OrdinarySessionBrowser browser, string password = Credential, string name = Owner)
    {
        var form = await browser.FormAsync(OrdinarySessionBrowser.Login);
        form[Username] = name;
        form[Password] = password;
        using var result = await browser.PostAsync(OrdinarySessionBrowser.Login, form);
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal(Verify, result.Headers.Location?.OriginalString);
        await browser.RequireAnonymousAsync();
        return await browser.FormAsync(Verify);
    }

    /// <summary>Accepts only a redirect to the ordinary session or the generic failure without reflecting proof.</summary>
    internal static async Task<bool> FinishAsync(OrdinarySessionBrowser browser, Dictionary<string, string> form, string code)
    {
        const string Failure = "We couldn’t verify this code.";
        using var response = await browser.PostAsync(Verify, new(form)
        {
            [Code] = code
        });
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.Equal(OrdinarySessionBrowser.Home, response.Headers.Location?.OriginalString);
            return true;
        }
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(response, Failure));
        return false;
    }
}
