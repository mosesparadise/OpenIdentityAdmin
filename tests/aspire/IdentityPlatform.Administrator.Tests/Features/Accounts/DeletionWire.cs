using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Independently verifies the finite deletion representations and the two transport-specific URLs.</summary>
internal static class DeletionWire
{
    internal const string Review = "/deletion", Job = "/deletion-job", Resume = "/resume";
    internal const string Pending = "pending", Completed = "completed", Paused = "intervention-required";
    internal const string AcceptedEvent = "UserDeletionAccepted", CompletedEvent = "UserDeletionCompleted", ResumedEvent = "UserDeletionResumed";
    private const string Segment = "/";
    private const string Id = "id", Name = "userName", Enabled = "enabled", Expiry = "expiresAt";
    private const string JobId = "jobId", User = "userId", State = "state", Url = "statusUrl", Tag = "^\"[0-9a-f]{64}\"$", JobFormat = "^[0-9a-f]{32}$";

    /// <summary>Constructs the canonical path for the selected boundary without trusting values from an HTTP response.</summary>
    internal static string Path(string id, bool direct = true) =>
        (direct ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + Segment + Uri.EscapeDataString(id);

    /// <summary>Obtains the review through the chosen transport and verifies that it omits all other profile information.</summary>
    internal static async Task<string> ReviewAsync(ApplicationHttpFixture test, string id, string name, bool enabled, bool direct = true)
    {
        using var response = await test.CatalogueAsync(HttpMethod.Get, Path(id, direct) + Review, direct: direct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(test, response, [Enabled, Expiry, Id, Name]);
        Assert.Equal((id, name, enabled), (json.RootElement.GetProperty(Id).GetString(), json.RootElement.GetProperty(Name).GetString(),
            json.RootElement.GetProperty(Enabled).GetBoolean()));
        return Version(response);
    }

    /// <summary>Sends one request, preserving the operation-specific proof and the reviewed conditional header.</summary>
    internal static Task<HttpResponseMessage> DeleteAsync(ApplicationHttpFixture test, string id, string? tag, bool direct = true, string? proof = null) =>
        test.CatalogueAsync(HttpMethod.Delete, Path(id, direct), version: tag, direct: direct, csrf: proof);

    /// <summary>Requires a durable receipt with an independently computed same-boundary status path.</summary>
    internal static async Task<string> ReceiptAsync(ApplicationHttpFixture test, HttpResponseMessage response, string id, bool direct = true, DateTimeOffset? accessExpiry = null)
    {
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        using var json = await ReadAsync(test, response, [Expiry, JobId, Url], accessExpiry);
        Assert.Null(response.Headers.ETag);
        var expected = Path(id, direct) + Job;
        Assert.Equal(expected, response.Headers.Location?.OriginalString);
        Assert.Equal(expected, json.RootElement.GetProperty(Url).GetString());
        var job = json.RootElement.GetProperty(JobId).GetString()!;
        Assert.Matches(JobFormat, job);
        return job;
    }

    /// <summary>Checks the exact username result on the management directory after closure and before the worker starts.</summary>
    internal static async Task RequireHiddenAsync(ApplicationHttpFixture test, string name)
    {
        const string Query = "?search=", Items = "items";
        using var result = await test.DirectGetAsync(UserDirectoryData.ApiCollection + Query + Uri.EscapeDataString(name));
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var json = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Empty(json.RootElement.GetProperty(Items).EnumerateArray());
    }

    /// <summary>Checks fresh job status after the profile has disappeared and obtains the revision required for explicit resume.</summary>
    internal static async Task<string> StatusAsync(ApplicationHttpFixture test, string id, string job, string state, bool direct = true)
    {
        using var response = await test.CatalogueAsync(HttpMethod.Get, Path(id, direct) + Job, direct: direct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = await ReadAsync(test, response, [Expiry, JobId, State, User]);
        Assert.Equal((job, id, state), (json.RootElement.GetProperty(JobId).GetString(), json.RootElement.GetProperty(User).GetString(),
            json.RootElement.GetProperty(State).GetString()));
        return Version(response);
    }

    /// <summary>Checks exact property names and a finite source-bound deadline without writing any response body to test diagnostics.</summary>
    private static async Task<JsonDocument> ReadAsync(ApplicationHttpFixture test, HttpResponseMessage response, string[] fields, DateTimeOffset? accessExpiry = null)
    {
        Assert.True(response.Headers.CacheControl?.NoStore);
        var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(fields, json.RootElement.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.InRange(json.RootElement.GetProperty(Expiry).GetDateTimeOffset(), test.Now, accessExpiry ?? test.SignedAccessExpiry);
        return json;
    }

    /// <summary>Requires one strong opaque transport validator.</summary>
    private static string Version(HttpResponseMessage response)
    {
        var version = response.Headers.ETag;
        Assert.NotNull(version);
        Assert.Matches(Tag, version.ToString());
        return version.ToString();
    }
}
