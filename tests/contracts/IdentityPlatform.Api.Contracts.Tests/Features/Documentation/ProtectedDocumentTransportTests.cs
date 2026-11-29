using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Documentation;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Documentation;

/// <summary>Exercises the closed documentation backchannel, its source deadline and cross-surface permission projection.</summary>
public sealed class ProtectedDocumentTransportTests
{
    private const string Host = "https://admin-api.example.test";
    private const string Path = "/openapi/v1.json";
    private const string Secret = "synthetic-server-held-access";
    private const string Grant = "applications.read";
    private const string Header = "X-Documentation-Expires";
    private const string Json = "application/json";
    private const string Operation = "/api/v1/applications";
    private const string Visible = "/bff/api/v1/applications";
    private const string Hidden = "/bff/api/v1/audiences";
    private const string Audience = "audiences.read";
    private const string Paths = "paths";
    private const string CurrentOpenApiVersion = "3.1.1";
    private const string FirstMajor = "1";
    private const string SameOrigin = "/";
    private const string Servers = "servers";
    private const string Url = "url";
    private const string RequiredPermission = "x-required-permission";
    private const string DocumentTitle = "Test contract";
    private const string Bearer = "Bearer";
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Deadline = Now.AddMinutes(1);
    private static readonly Uri Target = new(Host + Operation);

    /// <summary>Only a visible upstream operation can authorize one of the locally generated BFF operations.</summary>
    [Fact]
    public async Task Given_ApplicationReader_When_BrowserContractIsRequested_Then_OnlyAttestedOperationsAreEmitted()
    {
        var result = await ReadAsync(Document(Operation, Grant));
        var local = Document(Visible, Grant);
        local[Paths]![Hidden] = Document(Hidden, Audience)[Paths]![Hidden]!.DeepClone();
        var projected = JsonNode.Parse(result.Project(local))!;
        Assert.Equal(Deadline, result.ExpiresAt);
        Assert.NotNull(projected[Paths]![Visible]);
        Assert.Null(projected[Paths]![Hidden]);
        Assert.Null(projected[Paths]![Operation]);
    }

    /// <summary>Only the proxied Admin copy rebases its native server onto the fixed API origin; the BFF keeps its own relative server.</summary>
    [Fact]
    public async Task Given_NativeRelativeServer_When_DocumentsAreProjected_Then_EachNamesItsActualApiOrigin()
    {
        var result = await ReadAsync(Document(Operation, Grant));
        var downstream = JsonNode.Parse(result.Project(null))!;
        var local = JsonNode.Parse(result.Project(Document(Visible, Grant)))!;
        Assert.Equal(Host + SameOrigin, downstream[Servers]![0]![Url]!.GetValue<string>());
        Assert.Equal(SameOrigin, local[Servers]![0]![Url]!.GetValue<string>());
    }

    /// <summary>An upstream redirect, authentication failure or unexpected error cannot be relayed as successful documentation.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Found)]
    public async Task Given_UpstreamDenial_When_DocumentIsRequested_Then_StatusIsPreservedOnlyForAuthorityDenials(HttpStatusCode status)
    {
        if (status == HttpStatusCode.Found)
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(Document(Operation, Grant), status: status));
            return;
        }
        var error = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => ReadAsync(Document(Operation, Grant), status: status));
        Assert.Equal((int)status, error.Status);
    }

    /// <summary>A signed source lifetime and the OAuth backchannel lifetime can differ in either direction.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task Given_IndependentSourceAndBrowserDeadlines_When_DocumentIsRead_Then_TheEarlierDeadlineLimitsTheReader(int offset)
    {
        var source = Deadline.AddSeconds(offset);
        var result = await ReadAsync(Document(Operation, Grant), () => source.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
        Assert.Equal(offset < 0 ? source : Deadline, result.ExpiresAt);
    }

    /// <summary>Rejects absent, noncanonical or out-of-range upstream source deadlines before exposing any document.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("0123")]
    [InlineData("9223372036854775807")]
    public async Task Given_UnboundSourceDeadline_When_DocumentIsRead_Then_TheResponseIsRejected(string? value) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(Document(Operation, Grant), deadline: () => value));

    /// <summary>Rejects a document from the wrong major, API surface or server origin.</summary>
    [Theory]
    [InlineData(Operation, "2", SameOrigin)]
    [InlineData(Visible, FirstMajor, SameOrigin)]
    [InlineData(Operation, FirstMajor, Host)]
    public async Task Given_SubstitutedDocument_When_BffReadsIt_Then_TheContractIsRejected(string path, string version, string server) =>
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadAsync(Document(path, Grant, version, server)));

    /// <summary>Builds a single reviewed operation with no component dependencies.</summary>
    private static JsonObject Document(string path, string permission, string version = FirstMajor, string server = SameOrigin) =>
        JsonSerializer.SerializeToNode(new
        {
            openapi = CurrentOpenApiVersion,
            info = new
            {
                title = DocumentTitle,
                version
            },
            servers = new[] { new { url = server } },
            paths = new Dictionary<string, object> { [path] = new { get = new Dictionary<string, string> { [RequiredPermission] = permission } } },
            components = new JsonObject()
        })!.AsObject();

    /// <summary>Checks the actual single outbound request and supplies one independent upstream response.</summary>
    private static async Task<DocumentationResult> ReadAsync(JsonObject document, Func<string?>? deadline = null, HttpStatusCode status = HttpStatusCode.OK)
    {
        using var handler = new Handler(document, deadline is null ? Deadline.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) : deadline(), status);
        using var client = new HttpClient(handler);
        return await DocumentationTransport.ReadAsync(client, Target, BrowserAccessCredential.Capture(Secret, Deadline, Now)!, TestContext.Current.CancellationToken);
    }

    /// <summary>Asserts the exact HTTPS destination, credential source and header allowlist at the HTTP transport boundary.</summary>
    private sealed class Handler(JsonObject source, string? deadline, HttpStatusCode status) : HttpMessageHandler
    {
        /// <summary>Inspects the outgoing request before returning the configured upstream status, document and expiry.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(Host + Path, request.RequestUri!.AbsoluteUri);
            Assert.Equal(Bearer, request.Headers.Authorization!.Scheme);
            Assert.Equal(Secret, request.Headers.Authorization.Parameter);
            Assert.Equal(Json, Assert.Single(request.Headers.Accept).MediaType);
            Assert.False(request.Headers.Contains(HeaderNames.Cookie));
            Assert.Null(request.Content);
            var response = new HttpResponseMessage(status) { Content = new StringContent(source.ToJsonString(), Encoding.UTF8, Json) };
            if (deadline is not null)
            {
                response.Headers.Add(Header, deadline);
            }
            return Task.FromResult(response);
        }
    }
}
