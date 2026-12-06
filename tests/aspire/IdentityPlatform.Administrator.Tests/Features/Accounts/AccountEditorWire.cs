using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Uses the production HTTP contract and records only public profile fields and the response validator.</summary>
internal static class AccountEditorWire
{
    internal const string Name = "Ordinary.Amber";
    internal const string Renamed = "Ordinary.Bravo";
    internal const string Email = "amber@example.test";
    internal const string OtherEmail = "bravo@example.test";
    private const string TokenPath = "/antiforgery/token";
    private const string Token = "requestToken";
    private const string IdField = "id";
    private const string NameField = "userName";
    private const string EmailField = "email";
    private const string EnabledField = "enabled";
    private const string ExpiryField = "expiresAt";
    private const string Separator = "/";
    private const string StrongTag = "^\"[a-f0-9]{64}\"$";
    private static readonly string[] Fields = [EmailField, EnabledField, ExpiryField, IdField, NameField];

    /// <summary>Obtains a genuine same-session proof from the account family's own endpoint.</summary>
    internal static async Task<string> ProofAsync(ApplicationHttpFixture test, string suffix = "")
    {
        using var response = await test.Browser.GetAsync(UserDirectoryData.BrowserCollection + suffix + TokenPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty(Token).GetString()!;
    }

    /// <summary>Calls the user collection or a canonical account ID using the actual cookie session or signed access token.</summary>
    internal static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, HttpMethod method, bool direct, string? id = null,
        string? name = null, string? email = null, string? version = null, string? proof = null, bool authenticated = true)
    {
        var path = direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection;
        var body = name is null ? null : JsonSerializer.Serialize(new
        {
            userName = name,
            email
        });
        return test.CatalogueAsync(method, id is null ? path : path + Separator + Uri.EscapeDataString(id),
            body, version, direct, authenticated, proof);
    }

    /// <summary>Checks the finite body, deadline, strong transport-only ETag and cache instructions at both boundaries.</summary>
    internal static async Task<(string Id, string Tag)> ProfileAsync(ApplicationHttpFixture test, HttpResponseMessage response,
        HttpStatusCode status, string name, string? email, bool enabled = true)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        var tag = response.Headers.ETag;
        Assert.NotNull(tag);
        Assert.False(tag.IsWeak);
        Assert.Matches(StrongTag, tag.ToString());
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.Equal(Fields, root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(name, root.GetProperty(NameField).GetString());
        Assert.Equal(email, root.GetProperty(EmailField).GetString());
        Assert.Equal(enabled, root.GetProperty(EnabledField).GetBoolean());
        Assert.InRange(root.GetProperty(ExpiryField).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var id = root.GetProperty(IdField).GetString();
        Assert.False(string.IsNullOrWhiteSpace(id));
        return (id!, tag.ToString());
    }

    /// <summary>Returns independent status and sanitized problem evidence from one completed API or cookie-backed request.</summary>
    internal static async Task DeniedAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;
        await UserDirectoryHttpTests.RequireProblemAsync(response, status);
        Assert.Null(response.Headers.ETag);
    }
}
