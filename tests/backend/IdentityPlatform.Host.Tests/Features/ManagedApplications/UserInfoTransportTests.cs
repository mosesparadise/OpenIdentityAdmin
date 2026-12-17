using System.Text;
using IdentityPlatform.AuthServer.Features.Protocol.UserInfo;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using OpenIddict.Server;
using static OpenIddict.Server.AspNetCore.OpenIddictServerAspNetCoreHandlers;

namespace IdentityPlatform.Host.Tests.Features.ManagedApplications;

/// <summary>Exercises exact UserInfo framing before native extraction, including HTTP/2 bodies without length or transfer headers.</summary>
public sealed class UserInfoTransportTests
{
    private const string Cleartext = "http";
    private const string Secure = "https";
    private const string Alias = "/connect/%75serinfo";
    private const string DuplicateForm = "access_token=first&access_token=second";
    private const string ExtraForm = "client_id=other";
    private const string TokenForm = "access_token=synthetic.token";
    private const string TokenQuery = "?access_token=synthetic";
    private const string HeaderSeparator = ",";
    private const string BearerPrefix = "Bearer ";
    private const int OversizedLength = 16_385;

    private const string Path = "/connect/userinfo";
    private const string FormType = "application/x-www-form-urlencoded";
    private const string Header = "Bearer synthetic.token";

    /// <summary>Only one canonical secure bearer transport is admitted; no query, duplicate, alias or body normalization widens it.</summary>
    [Theory]
    [InlineData(UserInfoFraming.GetHeader, true)]
    [InlineData(UserInfoFraming.PostHeader, true)]
    [InlineData(UserInfoFraming.PostForm, true)]
    [InlineData(UserInfoFraming.BodylessPost, true)]
    [InlineData(UserInfoFraming.Http2PostBody, false)]
    [InlineData(UserInfoFraming.ChunkedPostBody, false)]
    [InlineData(UserInfoFraming.FormLengthMismatch, false)]
    [InlineData(UserInfoFraming.MalformedUtf8, false)]
    [InlineData(UserInfoFraming.PreparsedForm, false)]
    [InlineData(UserInfoFraming.Missing, true)]
    [InlineData(UserInfoFraming.Query, false)]
    [InlineData(UserInfoFraming.DuplicateHeader, false)]
    [InlineData(UserInfoFraming.DuplicateForm, false)]
    [InlineData(UserInfoFraming.Mixed, false)]
    [InlineData(UserInfoFraming.ExtraForm, false)]
    [InlineData(UserInfoFraming.Cleartext, false)]
    [InlineData(UserInfoFraming.RawAlias, false)]
    [InlineData(UserInfoFraming.GetBody, false)]
    [InlineData(UserInfoFraming.Http2Body, false)]
    [InlineData(UserInfoFraming.CombinedHeader, false)]
    [InlineData(UserInfoFraming.OversizedHeader, false)]
    public async Task Given_UserInfoRequest_When_RawFramingIsChecked_Then_OnlyOneCanonicalTransportReachesNativeValidation(UserInfoFraming defect, bool accepted)
    {
        var http = Request(defect);
        var transaction = new OpenIddictServerTransaction { EndpointType = OpenIddictServerEndpointType.UserInfo };
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(http.Request);
        var context = new OpenIddictServerEvents.ExtractUserInfoRequestContext(transaction);
        var extractor = new UserInfoTransport(new ExtractGetOrPostRequest<OpenIddictServerEvents.ExtractUserInfoRequestContext>());
        await extractor.HandleAsync(context);
        Assert.Equal(accepted, transaction.Request is not null);
        Assert.Equal(!accepted, context.IsRejected);
    }

    /// <summary>Bind the original browser transport even when a later handler replaces it with another plausible origin.</summary>
    [Fact]
    public async Task Given_ExtractedBrowserBearer_When_OriginOrCookiePresenceChanges_Then_TheOriginalBindingFails()
    {
        const string first = "https://one.example.test", second = "https://two.example.test", cookie = "synthetic=present";
        var http = Request(UserInfoFraming.BodylessPost);
        http.Request.Headers.Origin = first;
        var transaction = new OpenIddictServerTransaction { EndpointType = OpenIddictServerEndpointType.UserInfo };
        transaction.Properties[typeof(HttpRequest).FullName!] = new WeakReference<HttpRequest>(http.Request);
        var extractor = new UserInfoTransport(new ExtractGetOrPostRequest<OpenIddictServerEvents.ExtractUserInfoRequestContext>());
        await extractor.HandleAsync(new OpenIddictServerEvents.ExtractUserInfoRequestContext(transaction));
        var binding = transaction.GetProperty<UserInfoTransport.BrowserBinding>(typeof(UserInfoTransport.BrowserBinding).FullName!);
        Assert.NotNull(binding);
        Assert.True(binding.Matches(transaction));
        http.Request.Headers.Origin = second;
        Assert.False(binding.Matches(transaction));
        http.Request.Headers.Origin = first;
        http.Request.Headers.Cookie = cookie;
        Assert.False(binding.Matches(transaction));
    }

    /// <summary>Construct the raw request with explicit server framing and the selected independent variation.</summary>
    private static DefaultHttpContext Request(UserInfoFraming defect)
    {
        var http = new DefaultHttpContext();
        http.Features.Set<IHttpRequestBodyDetectionFeature>(new Body(defect is UserInfoFraming.Http2Body or UserInfoFraming.Http2PostBody));
        http.Request.Scheme = defect == UserInfoFraming.Cleartext ? Cleartext : Secure;
        http.Request.Path = Path;
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = defect == UserInfoFraming.RawAlias ? Alias : Path;
        var post = defect is UserInfoFraming.PostHeader or UserInfoFraming.PostForm or UserInfoFraming.DuplicateForm or UserInfoFraming.Mixed or
            UserInfoFraming.ExtraForm or UserInfoFraming.MalformedUtf8 or UserInfoFraming.FormLengthMismatch or UserInfoFraming.PreparsedForm;
        http.Request.Method = post ? HttpMethods.Post : HttpMethods.Get;
        http.Request.Headers.Authorization = defect is UserInfoFraming.PostForm or UserInfoFraming.DuplicateForm or UserInfoFraming.ExtraForm or
            UserInfoFraming.MalformedUtf8 or UserInfoFraming.FormLengthMismatch or UserInfoFraming.PreparsedForm or UserInfoFraming.Missing ? [] : Header;
        if (post)
        {
            var body = defect switch
            {
                UserInfoFraming.PostHeader => string.Empty,
                UserInfoFraming.DuplicateForm => DuplicateForm,
                UserInfoFraming.ExtraForm => ExtraForm,
                _ => TokenForm
            };
            http.Request.ContentType = FormType;
            http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
            http.Request.ContentLength = http.Request.Body.Length;
        }
        Apply(http, defect);
        return http;
    }

    /// <summary>Changes one transport fact independently of native query/form parsing.</summary>
    private static void Apply(DefaultHttpContext http, UserInfoFraming defect)
    {
        switch (defect)
        {
            case UserInfoFraming.Query:
                http.Request.QueryString = new(TokenQuery);
                break;
            case UserInfoFraming.DuplicateHeader:
                http.Request.Headers.Authorization = new([Header, Header]);
                break;
            case UserInfoFraming.CombinedHeader:
                http.Request.Headers.Authorization = Header + HeaderSeparator + Header;
                break;
            case UserInfoFraming.OversizedHeader:
                http.Request.Headers.Authorization = BearerPrefix + new string('a', OversizedLength);
                break;
            case UserInfoFraming.GetBody:
                http.Request.ContentLength = 1;
                break;
            case UserInfoFraming.Http2PostBody:
            case UserInfoFraming.BodylessPost:
                http.Request.Method = HttpMethods.Post;
                break;
            case UserInfoFraming.ChunkedPostBody:
                const string chunked = "chunked";
                http.Request.Method = HttpMethods.Post;
                http.Request.Headers.TransferEncoding = chunked;
                break;
            case UserInfoFraming.FormLengthMismatch:
                http.Request.ContentLength++;
                break;
            case UserInfoFraming.MalformedUtf8:
                http.Request.Body = new MemoryStream([byte.MaxValue]);
                http.Request.ContentLength = 1;
                break;
            case UserInfoFraming.PreparsedForm:
                http.Request.Form = new FormCollection([]);
                break;
        }
    }

    /// <summary>Models the actual server body's framing signal when HTTP/2 omits both legacy body headers.</summary>
    private sealed class Body(bool canHaveBody) : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => canHaveBody;
    }
}

/// <summary>Names independent transport controls while leaving missing credentials for native bearer validation.</summary>
public enum UserInfoFraming
{
    GetHeader, PostHeader, PostForm, Missing, Query, DuplicateHeader, DuplicateForm, Mixed, ExtraForm, Cleartext, RawAlias, GetBody, Http2Body, CombinedHeader, OversizedHeader,
    BodylessPost, Http2PostBody, ChunkedPostBody, FormLengthMismatch, MalformedUtf8, PreparsedForm
}
