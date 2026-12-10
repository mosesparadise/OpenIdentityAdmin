using System.Net;
using System.Text;
using IdentityPlatform.Admin.Bff.Features.BrowserSessions;
using IdentityPlatform.Admin.Bff.Features.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IdentityPlatform.Host.Tests.Features.Users;

/// <summary>Supplies independently specified synthetic wire records and observes the sole downstream send without a session database.</summary>
internal static class UserDeletionProbe
{
    internal const string Api = "https://api.example.test/", Site = "https://bff.example.test", IssuerOrigin = "https://issuer.example.test/";
    internal const string Host = "bff.example.test", Root = "/", Id = "subject+one", EncodedId = "subject%2Bone";
    internal const string BrowserPath = "/bff/api/v1/users/", ApiPath = "/api/v1/users/";
    internal const string ReviewSuffix = "/deletion", JobSuffix = "/deletion-job", ResumeSuffix = "/deletion-job/resume";
    internal const string NativeJobPath = ApiPath + EncodedId + JobSuffix, BrowserJobPath = BrowserPath + EncodedId + JobSuffix;
    internal const string Tag = "\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"";
    internal const string Job = "0123456789abcdef0123456789abcdef", EmptyJob = "00000000000000000000000000000000";
    internal const string Credential = "synthetic-bearer", Proof = "synthetic-proof", Json = "application/json", Replay = "Idempotency-Key";
    internal const string ReviewJson = """{"id":"subject+one","userName":"Example","enabled":false,"expiresAt":"2030-01-01T00:00:00Z"}""";
    internal const string ReceiptJson = """{"jobId":"0123456789abcdef0123456789abcdef","statusUrl":"/api/v1/users/subject%2Bone/deletion-job","expiresAt":"2030-01-01T00:00:00Z"}""";
    internal const string StatusJson = """{"jobId":"0123456789abcdef0123456789abcdef","userId":"subject+one","state":"pending","expiresAt":"2030-01-01T00:00:00Z"}""";
    internal static readonly DateTimeOffset Observation = new(2029, 12, 31, 23, 59, 0, TimeSpan.Zero);
    internal static readonly UserDeletionAction[] Actions = [UserDeletionAction.Review, UserDeletionAction.Delete, UserDeletionAction.Status, UserDeletionAction.Resume];

    /// <summary>Uses only canonical synthetic destinations for parser tests.</summary>
    internal static ServiceProvider Services() => new ServiceCollection().AddSingleton(new BrowserSessionDestinations(IssuerOrigin, Site + Root)).BuildServiceProvider();

    /// <summary>Constructs the independent method and raw target for one exact route, with proof only for a mutation.</summary>
    internal static DefaultHttpContext Incoming(IServiceProvider services, UserDeletionAction action)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Host = new(Host);
        http.Request.Method = Method(action).Method;
        http.Request.Headers.Origin = Site;
        http.Request.Path = BrowserPath + Id + Suffix(action);
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = BrowserPath + EncodedId + Suffix(action);
        if (Write(action))
        {
            http.Request.Headers[BrowserRequestPolicy.JsonAntiforgeryHeader] = Proof;
            http.Request.Headers.IfMatch = Tag;
        }
        return http;
    }

    /// <summary>Returns an independently authored success body with only the allowed headers for its route.</summary>
    internal static HttpResponseMessage Response(UserDeletionAction action)
    {
        var response = new HttpResponseMessage(Write(action) ? HttpStatusCode.Accepted : HttpStatusCode.OK)
        {
            Content = Content(Write(action) ? ReceiptJson : action == UserDeletionAction.Review ? ReviewJson : StatusJson)
        };
        response.Headers.TryAddWithoutValidation(Write(action) ? HeaderNames.Location : HeaderNames.ETag, Write(action) ? NativeJobPath : Tag);
        return response;
    }

    /// <summary>Supplies UTF-8 response content while retaining the native media and length framing.</summary>
    internal static StringContent Content(string value) => new(value, Encoding.UTF8, Json);

    /// <summary>Invokes the real transport using one original retained synthetic credential and the ordinary cancellation token.</summary>
    internal static Task<UserDeletionResult> SendAsync(HttpClient client, UserDeletionAction action) => UserDeletionTransport.SendAsync(client, new Uri(Api),
        BrowserAccessCredential.Capture(Credential, Observation.AddMinutes(1), Observation)!,
        new UserDeletionRequest(Id, action, Write(action) ? Tag : null), TestContext.Current.CancellationToken);

    /// <summary>Distinguishes bodyless admissions from the independent observations without using the production request classifier.</summary>
    private static bool Write(UserDeletionAction action) => action is UserDeletionAction.Delete or UserDeletionAction.Resume;

    /// <summary>Fixes the expected verb for the independently selected test operation.</summary>
    private static HttpMethod Method(UserDeletionAction action) => action == UserDeletionAction.Delete ? HttpMethod.Delete :
        action == UserDeletionAction.Resume ? HttpMethod.Post : HttpMethod.Get;

    /// <summary>Fixes the target suffix independently of the production route builder.</summary>
    private static string Suffix(UserDeletionAction action) => action switch
    {
        UserDeletionAction.Review => ReviewSuffix,
        UserDeletionAction.Status => JobSuffix,
        UserDeletionAction.Resume => ResumeSuffix,
        _ => string.Empty
    };

    /// <summary>Counts sends and inspects the actual fixed API request before yielding a controlled response.</summary>
    internal sealed class Handler(UserDeletionAction action, Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        internal int Sends
        {
            get;
            private set;
        }

        /// <summary>Requires canonical target, original precondition and server bearer with no browser credential, proof or retry payload.</summary>
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sends++;
            Assert.Equal(Method(action), request.Method);
            Assert.Equal(Api.TrimEnd('/') + ApiPath + EncodedId + Suffix(action), request.RequestUri?.AbsoluteUri);
            Assert.Equal(Credential, request.Headers.Authorization?.Parameter);
            Assert.Null(request.Content);
            Assert.False(request.Headers.Contains(HeaderNames.Cookie));
            Assert.False(request.Headers.Contains(BrowserRequestPolicy.JsonAntiforgeryHeader));
            Assert.False(request.Headers.Contains(Replay));
            Assert.Equal(Write(action) ? [Tag] : Array.Empty<string>(), request.Headers.IfMatch.Select(tag => tag.ToString()));
            return Task.FromResult(respond());
        }
    }
}
