using IdentityPlatform.AuthServer.Features.Accounts.Devices;
using IdentityPlatform.AuthServer.Features.Accounts.Shared;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using OpenIddict.Server;

namespace IdentityPlatform.Host.Tests.Features.Devices;

/// <summary>Exercises human code entry through the verification page with ordinary form and issuer-origin constraints.</summary>
public sealed class DeviceVerificationFormTests
{
    private const string PageNonce = "page-nonce";
    private const string Issuer = "https://issuer.example.test";
    private const string AnotherIssuer = "https://client.example.test";
    private const string Https = "https";
    private const string Http = "http";
    private const string Path = "/account/device";
    private const string OtherPath = "/account/login";
    private const string SubPath = "/site";
    private const string Query = "?step=1";
    private const string Authorization = "Bearer example";
    private const string CodeField = "UserCode";
    private const string ProofField = "__RequestVerificationToken";
    private const string Proof = "form-proof";
    private const string Media = "application/x-www-form-urlencoded";
    private const string Code = "ABCD-EFGH";

    /// <summary>The browser can enter a code only at the issuer's literal HTTPS verification page, without a query or bearer credential.</summary>
    [Theory]
    [InlineData(Https, "", Path, "", Path, false, true)]
    [InlineData(Http, "", Path, "", Path, false, false)]
    [InlineData(Https, SubPath, Path, "", Path, false, false)]
    [InlineData(Https, "", OtherPath, "", Path, false, false)]
    [InlineData(Https, "", Path, Query, Path, false, false)]
    [InlineData(Https, "", Path, "", Path, true, false)]
    [InlineData(Https, "", Path, "", OtherPath, false, false)]
    public void Given_DeviceVerificationPage_When_BrowserOpensTheForm_Then_OnlyItsExactTargetIsAccepted(
        string scheme, string prefix, string path, string query, string raw, bool hasAuthorization, bool expected)
    {
        using var services = Services();
        var page = Page(services);
        page.Request.Scheme = scheme;
        page.Request.PathBase = prefix;
        page.Request.Path = path;
        page.Request.QueryString = new QueryString(query);
        page.HttpContext.Features.Get<IHttpRequestFeature>()!.RawTarget = raw;
        if (hasAuthorization)
        {
            page.Request.Headers.Authorization = Authorization;
        }
        if (expected)
        {
            Assert.IsType<PageResult>(page.OnGet());
            Assert.Single(page.Response.Headers.SetCookie);
        }
        else
        {
            Assert.IsType<BadRequestResult>(page.OnGet());
            Assert.Equal(0, page.Response.Headers.SetCookie.Count);
        }
    }

    /// <summary>Blank, overlong or unrecognized code characters and incomplete or foreign-origin forms stop before storage or sign-in.</summary>
    [Theory]
    [InlineData(null, Code, true)]
    [InlineData(AnotherIssuer, Code, true)]
    [InlineData(Issuer, Code, false)]
    [InlineData(Issuer, "", true)]
    [InlineData(Issuer, "012345678901234567890123456789012", true)]
    [InlineData(Issuer, "AB!D", true)]
    public async Task Given_HumanVerification_When_FormCannotIdentifyAValidCode_Then_ThePageRejectsIt(string? origin, string code, bool hasProof)
    {
        using var services = Services();
        var page = Page(services);
        page.Request.Method = HttpMethods.Post;
        page.Request.ContentType = Media;
        page.Request.Headers.Origin = origin;
        var values = new Dictionary<string, StringValues> { [CodeField] = code };
        if (hasProof)
        {
            values[ProofField] = Proof;
        }
        page.Request.Form = new FormCollection(values);
        Assert.IsType<BadRequestResult>(await page.OnPostAsync());
        Assert.Equal(0, page.Response.Headers.SetCookie.Count);
    }

    /// <summary>Creates the real issuer options and a disposable browser correlation protector.</summary>
    private static ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.Configure<OpenIddictServerOptions>(options => options.Issuer = new Uri(Issuer));
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        return services.BuildServiceProvider();
    }

    /// <summary>Supplies a normal HTTPS request to the Razor page model.</summary>
    private static IndexModel Page(IServiceProvider services)
    {
        var http = new DefaultHttpContext { RequestServices = services };
        http.Items[AccountPolicy.NonceItem] = PageNonce;
        http.Request.Scheme = Https;
        http.Request.Method = HttpMethods.Get;
        http.Request.Path = Path;
        http.Features.Get<IHttpRequestFeature>()!.RawTarget = Path;
        return new IndexModel { PageContext = new PageContext { HttpContext = http } };
    }
}
