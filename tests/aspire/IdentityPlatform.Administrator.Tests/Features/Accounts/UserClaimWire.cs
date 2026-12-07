using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Observes the bounded claim editor through real bearer and cookie HTTP requests with independent wire expectations.</summary>
internal static class UserClaimWire
{
    internal const string Department = "department", Support = "Support", Operations = "Operations", NativeType = "identityplatform.user.department";
    internal const string Suffix = "/claims";
    private const string Separator = "/", Assignments = "assignments", Options = "options", Type = "type", Value = "value", Values = "values";
    private const string Id = "id", Username = "userName", Deadline = "decisionExpiresAtUtc", StrongTag = "^\"[a-f0-9]{64}\"$";

    /// <summary>Submits only the chosen type and value when writing, using the original version and purpose-bound proof.</summary>
    internal static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, string id, string? value = null, string? tag = null,
        bool direct = true, string? proof = null, string type = Department)
    {
        var path = (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + Separator + Uri.EscapeDataString(id) + Suffix;
        return test.CatalogueAsync(value is null ? HttpMethod.Get : HttpMethod.Post, path,
            value is null ? null : JsonSerializer.Serialize(new
            {
                type,
                value
            }), tag, direct, csrf: proof);
    }

    /// <summary>Reads the complete review, preserving no raw legacy data in an assertion message.</summary>
    internal static Task<string> ReadAsync(ApplicationHttpFixture test, string id, bool direct, params string[] expected) =>
        ReviewAsync(test, id, direct, [Operations, Support], expected);

    /// <summary>Compares the exact live deployment options independently of the persisted assignments.</summary>
    internal static async Task<string> ReviewAsync(ApplicationHttpFixture test, string id, bool direct, string[] options, params string[] expected)
    {
        using var result = await SendAsync(test, id, direct: direct);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.Equal([Assignments, Deadline, Id, Options, Username], root.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, root.GetProperty(Id).GetString());
        Assert.Equal(AccountEditorWire.Name, root.GetProperty(Username).GetString());
        Assert.InRange(root.GetProperty(Deadline).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var option = Assert.Single(root.GetProperty(Options).EnumerateArray());
        Assert.Equal([Type, Values], option.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
        Assert.Equal(Department, option.GetProperty(Type).GetString());
        Assert.Equal(options.Order(StringComparer.Ordinal), option.GetProperty(Values).EnumerateArray().Select(x => x.GetString()).Order(StringComparer.Ordinal));
        var pairs = root.GetProperty(Assignments).EnumerateArray().ToArray();
        Assert.All(pairs, pair =>
        {
            Assert.Equal([Type, Value], pair.EnumerateObject().Select(x => x.Name).Order(StringComparer.Ordinal));
            Assert.Equal(Department, pair.GetProperty(Type).GetString());
        });
        Assert.Equal(expected.Order(StringComparer.Ordinal), pairs.Select(pair => pair.GetProperty(Value).GetString()).Order(StringComparer.Ordinal));
        var tag = result.Headers.ETag!.ToString();
        Assert.Matches(StrongTag, tag);
        return tag;
    }
}
