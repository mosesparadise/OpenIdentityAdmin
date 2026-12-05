using System.Net;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Exercises exact browser request framing and bounded management responses for an ordinary synthetic account.</summary>
public sealed class UserProfileProxyTests
{
    private const string Site = "https://bff.example.test";
    private const string Root = "/";
    private const string MissingEmail = """{"userName":"Example"}""";
    private const string Issuer = "https://issuer.example.test/";
    private const string Api = "https://api.example.test/";
    private const string Host = "bff.example.test";
    private const string Path = "/bff/api/v1/users/";
    private const string Id = "subject+one";
    private const string EncodedId = "subject%2Bone";
    private const string FullApiPath = "https://api.example.test/api/v1/users/subject%2Bone";
    private const string Input = """{"userName":"Example","email":null}""";
    private const string Output = """{"id":"subject+one","userName":"Example","email":null,"enabled":false,"expiresAt":"2030-01-01T00:00:00Z"}""";
    private const string Proof = "synthetic-proof";
    private const string Credential = "synthetic-bearer";
    private const string Media = "application/json";
    private const string TagName = "ETag";
    private const string UserName = "Example";
    private const string Extra = ""","extra":false}""";
    private const string End = "}";
    private const string WeakPrefix = "W/";
    private const string Tag = "\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"";
    private const string Different = "different";
    private static readonly DateTimeOffset Observation = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Checks the admitted browser profile is the only data sent to the fixed API and the strong tag survives independently.</summary>
    [Fact]
    public async Task Given_CurrentProfileUpdate_When_Proxying_Then_OnlyTheCanonicalAccountAndTagAreRetained()
    {
        using var services = Services();
        var input = await UserProfileRequest.ReadAsync(Incoming(services), HttpMethod.Put, Id);
        using var client = new HttpClient(new Probe(Success));
        var result = await SendAsync(client, input);
        Assert.Equal(StatusCodes.Status200OK, result.Status);
        Assert.Equal(Tag, result.Version);
        Assert.Equal(Id, result.Details!.Id);
        Assert.Equal(UserName, result.Details.UserName);
        Assert.Null(result.Details.Email);
        Assert.False(result.Details.Enabled);
    }

    /// <summary>Rejects invalid framing, extra fields or malformed preconditions and distinguishes a missing edit version.</summary>
    [Fact]
    public async Task Given_InvalidBrowserProfile_When_ParsingUpdate_Then_NoManagementOperationIsAvailable()
    {
        using var services = Services();
        Action<HttpContext>[] changes =
        [
            http => http.Request.Headers.Origin = Issuer,
            http => http.Request.Headers.Authorization = Credential,
            http => http.Request.Headers.Remove(BrowserRequestPolicy.JsonAntiforgeryHeader),
            http => http.Request.ContentLength = 1,
            http => http.Features.Get<IHttpRequestFeature>()!.RawTarget = Path + Id,
            http => http.Request.Body = Stream(MissingEmail),
            http => http.Request.Body = Stream(Input.Replace(End, Extra, StringComparison.Ordinal))
        ];
        foreach (var change in changes)
        {
            var http = Incoming(services);
            change(http);
            var error = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserProfileRequest.ReadAsync(http, HttpMethod.Put, Id));
            Assert.Equal(StatusCodes.Status400BadRequest, error.Status);
        }
        var weakVersion = Incoming(services);
        weakVersion.Request.Headers.IfMatch = WeakPrefix + Tag;
        var weak = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserProfileRequest.ReadAsync(weakVersion, HttpMethod.Put, Id));
        Assert.Equal(StatusCodes.Status412PreconditionFailed, weak.Status);
        var missingVersion = Incoming(services);
        missingVersion.Request.Headers.Remove(HeaderNames.IfMatch);
        var missing = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => UserProfileRequest.ReadAsync(missingVersion, HttpMethod.Put, Id));
        Assert.Equal(StatusCodes.Status428PreconditionRequired, missing.Status);
    }

    /// <summary>Rejects unrelated upstream accounts, unsubmitted values, ambiguous version headers and optional response body fields.</summary>
    [Fact]
    public async Task Given_UnrelatedOrMalformedUpstreamResult_When_Proxying_Then_NoProfileIsReleased()
    {
        using var services = Services();
        var input = await UserProfileRequest.ReadAsync(Incoming(services), HttpMethod.Put, Id);
        Action<HttpResponseMessage>[] changes =
        [
            response => response.Content = Json(Output.Replace(Id, Different, StringComparison.Ordinal)),
            response => response.Content = Json(Output.Replace(UserName, Different, StringComparison.Ordinal)),
            response => response.Content.Headers.ContentLength = 1,
            response => response.Headers.Remove(TagName),
            response => response.Headers.TryAddWithoutValidation(TagName, Tag),
            response => response.Headers.Location = new Uri(Issuer),
            response => response.StatusCode = HttpStatusCode.Accepted
        ];
        foreach (var change in changes)
        {
            using var client = new HttpClient(new Probe(() =>
            {
                var response = Success();
                change(response);
                return response;
            }));
            await Assert.ThrowsAsync<InvalidDataException>(() => SendAsync(client, input));
        }
        using var extra = new HttpClient(new Probe(() =>
        {
            var response = Success();
            response.Content = Json(Output.Replace(End, Extra, StringComparison.Ordinal));
            return response;
        }));
        await Assert.ThrowsAnyAsync<JsonException>(() => SendAsync(extra, input));
    }

    /// <summary>Preserves a protected target's finite conflict status on a detail read without exposing its upstream body.</summary>
    [Fact]
    public async Task Given_ProtectedAccount_When_ReadingProfile_Then_ConflictIsPreservedWithoutProfileData()
    {
        using var services = Services();
        var http = Incoming(services);
        http.Request.Method = HttpMethods.Get;
        http.Request.Body = System.IO.Stream.Null;
        http.Request.Headers.Remove(HeaderNames.IfMatch);
        http.Request.Headers.Remove(BrowserRequestPolicy.JsonAntiforgeryHeader);
        var input = await UserProfileRequest.ReadAsync(http, HttpMethod.Get, Id);
        using var client = new HttpClient(new Probe(() => new HttpResponseMessage(HttpStatusCode.Conflict) { Content = Json(Output) }));
        var result = await SendAsync(client, input);
        Assert.Equal(StatusCodes.Status409Conflict, result.Status);
        Assert.Null(result.Details);
        Assert.Null(result.Version);
    }

    /// <summary>Uses synthetic destinations and no session database during boundary-only tests.</summary>
    private static ServiceProvider Services() => new ServiceCollection().AddSingleton(new BrowserSessionDestinations(Issuer, Site + Root)).BuildServiceProvider();

    /// <summary>Constructs the decoded route and independently retained canonical request target seen by the server.</summary>
    private static DefaultHttpContext Incoming(IServiceProvider services)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Host = new(Host);
        http.Request.Method = HttpMethods.Put;
        http.Request.Headers.Origin = Site;
        http.Request.Path = Path + Id;
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = Path + EncodedId;
        http.Request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader] = Proof;
        http.Request.Headers.IfMatch = Tag;
        http.Request.ContentType = Media;
        http.Request.Body = Stream(Input);
        return http;
    }

    /// <summary>Wraps the exact UTF-8 input in a seekable fixture stream.</summary>
    private static MemoryStream Stream(string text) => new(Encoding.UTF8.GetBytes(text));

    /// <summary>Builds bounded UTF-8 JSON content with explicit media.</summary>
    private static StringContent Json(string text) => new(text, Encoding.UTF8, Media);

    /// <summary>Creates a successful API response with a version outside its profile body.</summary>
    private static HttpResponseMessage Success()
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = Json(Output) };
        response.Headers.TryAddWithoutValidation(TagName, Tag);
        return response;
    }

    /// <summary>Exercises the transport with a finite retained synthetic credential and the original test token.</summary>
    private static Task<UserProfileResponse> SendAsync(HttpClient client, UserProfileRequest input) =>
        UserProfileTransport.SendAsync(client, new(Api), BrowserAccessCredential.Capture(Credential, Observation, Observation.AddMinutes(-1))!,
            input, TestContext.Current.CancellationToken);

    /// <summary>Observes exactly the headers and finite payload admitted to the server-owned transport.</summary>
    private sealed class Probe(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        /// <summary>Checks the fixed method, canonical encoded ID and server credential while ensuring browser proof remains local.</summary>
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.True(request.Method == HttpMethod.Get || request.Method == HttpMethod.Put);
            Assert.Equal(FullApiPath, request.RequestUri?.AbsoluteUri);
            Assert.Equal(Credential, request.Headers.Authorization?.Parameter);
            Assert.False(request.Headers.Contains(HeaderNames.Cookie));
            Assert.False(request.Headers.Contains(BrowserRequestPolicy.JsonAntiforgeryHeader));
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal(Tag, Assert.Single(request.Headers.IfMatch).ToString());
                Assert.Equal(Input, await request.Content!.ReadAsStringAsync(cancellationToken));
            }
            else
            {
                Assert.Empty(request.Headers.IfMatch);
                Assert.Null(request.Content);
            }
            return respond();
        }
    }
}
