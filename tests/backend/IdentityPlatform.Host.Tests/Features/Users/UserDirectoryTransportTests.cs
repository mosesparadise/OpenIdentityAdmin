using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Admin.Bff.Features.Applications;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Directories;
using IdentityPlatform.Admin.Bff.Features.Users;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Core.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Verifies exact browser admission, bounded downstream response projection and observation expiry for user search.</summary>
public sealed class UserDirectoryTransportTests
{
    private const string Origin = "https://bff.example.test/";
    private const string Issuer = "https://issuer.example.test/";
    private const string Destination = "https://api.example.test/";
    private const string Host = "bff.example.test";
    private const string ForeignHost = "other.example.test";
    private const string ForeignOrigin = "https://other.example.test";
    private const string BrowserPath = "/bff/api/v1/users";
    private const string AliasedPath = "/bff/api/v1/%75sers";
    private const string Filter = "?search=aly&pageSize=1";
    private const string ApiTarget = "https://api.example.test/api/v1/users?search=aly&page=1&pageSize=1";
    private const string Search = "aly";
    private const string SyntheticCredential = "synthetic-server-credential";
    private const string Media = "application/json";
    private const string Valid = """{"items":[{"id":"ordinary","userName":"Alyssa","enabled":false}],"page":1,"pageSize":1,"hasMore":true,"expiresAt":"2030-01-01T00:00:00Z"}""";
    private static readonly DateTimeOffset Expiry = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private const int OtherPort = 444;
    private const string RepeatedSearch = "?search=aly&search=other";
    private const string ExcessSize = "?pageSize=101";
    private const string UnknownFilter = "?email=other";
    private const string Subject = "ordinary";
    private const string Name = "Alyssa";
    private const string Bearer = "Bearer";
    private const string EmptyRows = "[]";
    private const string SizeTwo = "2";
    private const string SizeOneField = "\"pageSize\":1";
    private const string SizeTwoField = "\"pageSize\":2";
    private const string Account = """{"id":"ordinary","userName":"Alyssa","enabled":false}""";
    private const string Enabled = "\"enabled\":false";
    private const string DuplicateEnabled = "\"enabled\":false,\"enabled\":true";
    private const string DuplicateAccount = """},{"id":"ordinary","userName":"Other","enabled":true}]""";
    private const string RowEnd = "}]";
    private static readonly string[] WrongSchema =
    [
        "\"enabled\":false,\"email\":\"private\"", "\"enabled\":\"false\"", "\"enabledX\":false"
    ];
    private static readonly (string Original, string Changed)[] InvalidValues =
    [
        ("\"page\":1", "\"page\":2"), (SizeOneField, SizeTwoField), (Name, "Unrelated"), (Subject, " padded"),
        ("00Z", "00+01:00"), ("[" + Account + "]", EmptyRows), (Enabled, DuplicateEnabled)
    ];

    /// <summary>A genuine same-origin query carries only the fixed search and canonical pagination fields.</summary>
    [Fact]
    public async Task Given_BodylessSameOriginGet_When_QueryIsAdmitted_Then_OnlyValidatedPagingAndSearchAreAvailable()
    {
        using var services = Services();
        var http = Incoming(services);
        var query = await DirectoryProxy.QueryAsync(http, UserDirectoryRules.BrowserPath);
        Assert.Equal(Search, query.Search);
        Assert.Equal(1, query.Page);
        Assert.Equal(1, query.PageSize);
    }

    /// <summary>Rejects aliased targets, foreign provenance, a browser bearer, actual body bytes and invalid query fields before any server credential lookup.</summary>
    [Fact]
    public async Task Given_AlteredBrowserRead_When_QueryIsAdmitted_Then_NoDownstreamRequestCanBeConstructed()
    {
        using var services = Services();
        Action<HttpContext>[] corrupt =
        [
            http => http.Request.Host = new(ForeignHost),
            http => http.Request.Host = new(Host, OtherPort),
            http => http.Request.Headers.Origin = ForeignOrigin,
            http => http.Request.Headers.Authorization = SyntheticCredential,
            http => http.Features.Get<IHttpRequestFeature>()!.RawTarget = AliasedPath + Filter,
            http => http.Request.Method = HttpMethods.Post,
            http => http.Request.Body = new MemoryStream([1]),
            http => http.Request.QueryString = new(RepeatedSearch),
            http => http.Request.QueryString = new(ExcessSize),
            http => http.Request.QueryString = new(UnknownFilter)
        ];
        foreach (var change in corrupt)
        {
            var http = Incoming(services);
            change(http);
            var failure = await Assert.ThrowsAsync<ApplicationProxyRejected>(() => DirectoryProxy.QueryAsync(http, UserDirectoryRules.BrowserPath));
            Assert.Equal(StatusCodes.Status400BadRequest, failure.Status);
        }
    }

    /// <summary>Proves the page originates from the one permitted API target and preserves a disabled user's exact identity and expiration.</summary>
    [Fact]
    public async Task Given_ValidatedSearch_When_ReadingUsers_Then_OnlyTheFixedBearerGetAndFinitePageAreUsed()
    {
        using var services = Services();
        var query = await DirectoryProxy.QueryAsync(Incoming(services), UserDirectoryRules.BrowserPath);
        using var client = new HttpClient(new Probe());
        var now = Expiry.AddMinutes(-1);
        var access = BrowserAccessCredential.Capture(SyntheticCredential, Expiry, now)!;
        var result = await UserDirectoryTransport.SendAsync(client, new(Destination), access, query, TestContext.Current.CancellationToken);
        Assert.Equal(new UserSummary(Subject, Name, false), Assert.Single(result.Items));
        Assert.True(result.HasMore);
        Assert.Equal(Expiry, result.ExpiresAt);
    }

    /// <summary>Rejects private, duplicate, missing or unrelated data before the browser can receive a buffered result.</summary>
    [Fact]
    public async Task Given_MalformedUserPage_When_ParsingTheUpstreamBody_Then_UnsafeFieldsAndPagingAreRejected()
    {
        using var services = Services();
        var query = await DirectoryProxy.QueryAsync(Incoming(services), UserDirectoryRules.BrowserPath);
        foreach (var replacement in WrongSchema)
        {
            var bytes = Encoding.UTF8.GetBytes(Valid.Replace(Enabled, replacement, StringComparison.Ordinal));
            Assert.ThrowsAny<JsonException>(() => UserDirectoryTransport.Parse(bytes, query));
        }
        foreach (var (original, changed) in InvalidValues)
        {
            var bytes = Encoding.UTF8.GetBytes(Valid.Replace(original, changed, StringComparison.Ordinal));
            Assert.Throws<InvalidDataException>(() => UserDirectoryTransport.Parse(bytes, query));
        }
        var two = ApplicationListQuery.Parse(new Dictionary<string, string[]> { [ApplicationListQuery.SizeParameter] = [SizeTwo] })!;
        var duplicate = Valid.Replace(SizeOneField, SizeTwoField, StringComparison.Ordinal).Replace(RowEnd, DuplicateAccount, StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => UserDirectoryTransport.Parse(Encoding.UTF8.GetBytes(duplicate), two));
    }

    /// <summary>All three independent deadlines bound the published page, and losing any authority suppresses the entire observation.</summary>
    [Fact]
    public void Given_ChangedObservationLifetimes_When_PublishingUsers_Then_TheEarliestLiveDeadlineWins()
    {
        var now = Expiry.AddMinutes(-1);
        var next = now.AddSeconds(1);
        var page = new UserPage([], 1, 1, false, Expiry);
        Assert.Equal(next, DirectoryProxy.Deadline(page.ExpiresAt, next, Expiry, now));
        Assert.Equal(next, DirectoryProxy.Deadline(page.ExpiresAt, Expiry, next, now));
        Assert.Equal(next, DirectoryProxy.Deadline(next, Expiry, Expiry, now));
        foreach (var (remote, first, current) in new (DateTimeOffset, DateTimeOffset?, DateTimeOffset?)[]
            { (now, Expiry, Expiry), (Expiry, now, Expiry), (Expiry, Expiry, now), (Expiry, null, Expiry), (Expiry, Expiry, null) })
        {
            var failure = Assert.Throws<ApplicationProxyRejected>(() => DirectoryProxy.Deadline(remote, first, current, now));
            Assert.Equal(StatusCodes.Status401Unauthorized, failure.Status);
        }
    }

    /// <summary>Registers only the canonical client and issuer origins to isolate policy from session and database services.</summary>
    private static ServiceProvider Services() => new ServiceCollection().AddSingleton(new BrowserSessionDestinations(Issuer, Origin)).BuildServiceProvider();

    /// <summary>Creates an HTTPS browser GET with a real request stream and no caller-provided authorization.</summary>
    private static DefaultHttpContext Incoming(IServiceProvider services)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Host = new(Host);
        http.Request.Method = HttpMethods.Get;
        http.Request.Path = BrowserPath;
        http.Request.QueryString = new(Filter);
        return http;
    }

    /// <summary>Inspects the single outgoing request without logging its synthetic credential.</summary>
    private sealed class Probe : HttpMessageHandler
    {
        /// <summary>Checks the fixed destination, server credential and absence of cookies before returning a bounded page.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal(ApiTarget, request.RequestUri?.AbsoluteUri);
            Assert.Equal(new AuthenticationHeaderValue(Bearer, SyntheticCredential), request.Headers.Authorization);
            Assert.False(request.Headers.Contains(HeaderNames.Cookie));
            Assert.Null(request.Content);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Valid, Encoding.UTF8, Media) });
        }
    }
}
