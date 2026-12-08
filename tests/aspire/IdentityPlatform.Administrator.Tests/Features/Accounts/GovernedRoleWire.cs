using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using Microsoft.AspNetCore.WebUtilities;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Drives only the admitted wire protocol over real TLS, with credentials confined to the issuer's reviewed form.</summary>
internal static class GovernedRoleWire
{
    internal const string ConfirmPath = "/account/administrator/roles/permissions/confirm", Intent = "Intent", Review = "Review", Action = "Action";
    internal const string Confirm = "Confirm", Cancel = "Cancel", Password = "Password", Code = "Code";
    internal const string Suffix = "/permissions", Change = "roles.permissions", Assign = "administrators.assign", Grant = "users.read";
    private const string Api = "/api/v1/roles/", Browser = "/bff/api/v1/roles/", ProofPath = Browser + "permissions/antiforgery/token";
    private const string Token = "requestToken", Allowed = "allowed", Granted = "granted", RoleId = "roleId", RoleName = "roleName", Expires = "expiresAt";
    private const int HandleLength = 32;
    private const string FormStart = "<form\\b[^>]*\\bid=\"", FormEnd = "\"[^>]*>[\\s\\S]*?</form>";
    private const string Handle = "handle", Confirmation = "confirmationUrl", StrongTag = "^\"[a-f0-9]{64}\"$";

    /// <summary>Calls the bearer API or the fixed cookie-backed route without offering either service a password or authenticator code.</summary>
    internal static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, string role, bool direct, bool? add = null, string? tag = null,
        string? proof = null, string permission = Grant)
    {
        var path = (direct ? Api : Browser) + Uri.EscapeDataString(role) + Suffix;
        return test.CatalogueAsync(add is null ? HttpMethod.Get : HttpMethod.Put, path,
            add is null ? null : JsonSerializer.Serialize(new
            {
                permission,
                add = add.Value
            }), tag, direct, csrf: proof);
    }

    /// <summary>Requires distinct allowed and actual grants, a strong validator and a decision expiry bounded by the retained credential.</summary>
    internal static async Task<string> ReadAsync(ApplicationHttpFixture test, string id, bool direct, bool present)
    {
        using var response = await SendAsync(test, id, direct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.Equal([Allowed, Expires, Granted, RoleId, RoleName], root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, root.GetProperty(RoleId).GetString());
        Assert.Equal(GrantCases.Auditor, root.GetProperty(RoleName).GetString());
        Assert.InRange(root.GetProperty(Expires).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var allowed = root.GetProperty(Allowed).EnumerateArray().Select(value => value.GetString()).ToArray();
        var granted = root.GetProperty(Granted).EnumerateArray().Select(value => value.GetString()).ToArray();
        Assert.Contains(Grant, allowed);
        Assert.DoesNotContain(Assign, allowed);
        Assert.Equal(present, granted.Contains(Grant, StringComparer.Ordinal));
        Assert.All(granted, grant => Assert.Contains(grant, allowed));
        var tag = response.Headers.ETag!.ToString();
        Assert.Matches(StrongTag, tag);
        return tag;
    }

    /// <summary>Acquires a session-bound proof with a purpose separate from role creation and account writes.</summary>
    internal static async Task<string> ProofAsync(ApplicationHttpFixture test)
    {
        using var response = await test.Browser.GetAsync(ProofPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty(Token).GetString()!;
    }

    /// <summary>Requires an opaque bounded reference from the API or a fixed-origin confirmation URL from the BFF.</summary>
    internal static async Task<string> PrepareAsync(ApplicationHttpFixture test, string role, bool add, string tag, bool direct)
    {
        using var response = await SendAsync(test, role, direct, add, tag, direct ? null : await ProofAsync(test));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.ETag);
        Assert.Null(response.Headers.Location);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.InRange(root.GetProperty(Expires).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var reference = direct ? Handle : Confirmation;
        Assert.Equal(new[] { reference, Expires }.Order(StringComparer.Ordinal), root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        var handle = root.GetProperty(reference).GetString()!;
        if (!direct)
        {
            var url = new Uri(handle);
            Assert.True(url.GetLeftPart(UriPartial.Authority) == test.Environment.Profile.Issuer.GetLeftPart(UriPartial.Authority) && url.AbsolutePath == ConfirmPath);
            handle = QueryHelpers.ParseQuery(url.Query)[Intent].Single()!;
        }
        Assert.True(handle.Length == HandleLength && handle.All(character => char.IsAsciiHexDigitLower(character)));
        return handle;
    }

    /// <summary>Collects the exact native fields rendered on the issuer. The returned dictionary never appears in assertion diagnostics.</summary>
    internal static async Task<Dictionary<string, string>> FormAsync(ApplicationHttpFixture test, string handle, bool cancel = false)
    {
        using var page = await test.IssuerClient.GetAsync(QueryHelpers.AddQueryString(ConfirmPath, Intent, handle), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.True(page.Headers.CacheControl?.NoStore);
        var html = await page.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(html.Contains(GrantCases.Auditor, StringComparison.Ordinal) && html.Contains(Grant, StringComparison.Ordinal));
        const string ConfirmForm = "confirm-permission", CancelForm = "cancel-permission";
        var match = Regex.Match(html, FormStart + (cancel ? CancelForm : ConfirmForm) + FormEnd,
            RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        Assert.True(match.Success);
        html = match.Value;
        var fields = new Dictionary<string, string>
        {
            [Intent] = AdministratorJourney.Input(html, Intent),
            [Review] = AdministratorJourney.Input(html, Review),
            [AdministratorJourney.Antiforgery] = AdministratorJourney.Input(html, AdministratorJourney.Antiforgery)
        };
        Assert.True(fields[Intent] == handle);
        return fields;
    }

    /// <summary>Sends only the already-reviewed issuer command and optionally the synthetic credentials, without retries or redirect following.</summary>
    internal static Task<HttpResponseMessage> SubmitAsync(ApplicationHttpFixture test, Dictionary<string, string> fields, string? code)
    {
        var body = new Dictionary<string, string>(fields, StringComparer.Ordinal) { [Action] = code is null ? Cancel : Confirm };
        if (code is not null)
        {
            body[Password] = test.Environment.Issuer.Account.Password;
            body[Code] = code;
        }
        return BrowserIssuerHttp.PostAsync(test.IssuerClient, ConfirmPath, body);
    }
}
