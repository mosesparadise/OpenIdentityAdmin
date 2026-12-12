using IdentityPlatform.AuthServer.Features.Accounts.Authenticator;
using IdentityPlatform.AuthServer.Features.Accounts.OrdinarySession;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Checks browser envelope purpose isolation and fixed-route boundaries before an issuer storage operation.</summary>
public sealed class OrdinarySessionPageTests
{
    private const string CookieName = "__Host-ordinary-account", Login = "/account/sign-in", RedirectQuery = "?returnUrl=/unexpected";
    private const string Handle = "synthetic-session-one", Replacement = "synthetic-session-two", Unknown = "invalid-protected-envelope";
    private const string Extra = "ReturnUrl", Password = "Password", Username = "Username";
    private const string FormType = "application/x-www-form-urlencoded";
    private const string HttpOnly = "httponly", Secure = "secure", Strict = "samesite=strict", Expires = "expires=", EqualsSign = "=";
    private const int ExcessiveLength = 513;

    /// <summary>Only a cookie envelope opens as a browser handle, and only a confirmation for that handle authorizes sign-out.</summary>
    [Fact]
    public void Given_SeparateProtectionPurposes_When_BrowserPresentsEnvelopes_Then_OnlyTheMatchingPurposeAndHandleSucceed()
    {
        var transport = new SessionBrowser(new EphemeralDataProtectionProvider());
        var context = new DefaultHttpContext();
        transport.Issue(context.Response, Handle);
        var header = Assert.Single(context.Response.Headers.SetCookie)!;
        var pair = header.Split(';')[0];
        var envelope = pair[(CookieName.Length + 1)..];
        Assert.StartsWith(CookieName + EqualsSign, pair, StringComparison.Ordinal);
        Assert.DoesNotContain(Handle, header, StringComparison.Ordinal);
        Assert.Contains(HttpOnly, header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Secure, header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Strict, header, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Expires, header, StringComparison.OrdinalIgnoreCase);
        context.Request.Headers.Cookie = pair;
        Assert.Equal(Handle, transport.Handle(context.Request));
        var confirmation = transport.Review(Handle);
        Assert.True(transport.Matches(Handle, confirmation));
        Assert.False(transport.Matches(Replacement, confirmation));
        Assert.False(transport.Matches(Handle, envelope));
        foreach (var invalid in new[] { confirmation, Unknown, new string('a', ExcessiveLength) })
        {
            context.Request.Headers.Cookie = CookieName + EqualsSign + invalid;
            Assert.Null(transport.Handle(context.Request));
        }
    }

    /// <summary>Untrusted query destinations and unexpected form data are rejected before any authority lookup.</summary>
    [Fact]
    public async Task Given_CallerSuppliedRouting_When_AccountFormsAreOpenedOrSubmitted_Then_FixedRoutesRejectIt()
    {
        var token = TestContext.Current.CancellationToken;
        var account = Attach(new AccountModel());
        var login = Attach(new SignInModel());
        var logout = Attach(new SignOutModel());
        Assert.Equal(Login, Assert.IsType<RedirectResult>(await account.OnGetAsync(token)).Url);
        Assert.IsType<PageResult>(login.OnGet());
        Assert.IsType<BadRequestResult>(await login.OnPostAsync(token));
        Assert.IsType<BadRequestResult>(await logout.OnPostAsync(token));
        account.Request.QueryString = login.Request.QueryString = logout.Request.QueryString = new(RedirectQuery);
        Assert.IsType<BadRequestResult>(await account.OnGetAsync(token));
        Assert.IsType<BadRequestResult>(login.OnGet());
        Assert.IsType<BadRequestResult>(await logout.OnGetAsync(token));
        login.Request.QueryString = QueryString.Empty;
        login.Request.ContentType = FormType;
        login.Request.Form = new FormCollection(new()
        {
            [Extra] = Login
        });
        Assert.IsType<BadRequestResult>(await login.OnPostAsync(token));
        login.Request.Form = new FormCollection(new()
        {
            [Username] = new[] { Handle, Replacement },
            [Password] = Handle
        });
        Assert.IsType<PageResult>(await login.OnPostAsync(token));
        Assert.True(login.Attempted);
    }

    /// <summary>Rejects untrusted HTTP, query strings and non-form submissions on every second-factor route.</summary>
    [Fact]
    public async Task Given_UnsafeAuthenticatorRequests_When_ProofIsSubmitted_Then_TransportFailsBeforeCredentialLookup()
    {
        var token = TestContext.Current.CancellationToken;
        var verify = Attach(new VerifyModel());
        Assert.IsType<BadRequestResult>(await verify.OnPostAsync(token));
        verify.Request.QueryString = new(RedirectQuery);
        Assert.IsType<BadRequestResult>(verify.OnGet());
        Assert.IsType<BadRequestResult>(await verify.OnPostAsync(token));
        verify.Request.Scheme = Uri.UriSchemeHttp;
        Assert.IsType<BadRequestResult>(verify.OnGet());
        Assert.IsType<BadRequestResult>(await verify.OnPostAsync(token));
        foreach (var form in new FactorPage[] { new ManageModel(), new CodesModel(), new RecoverModel() })
        {
            Attach(form);
            Assert.IsType<BadRequestResult>(await form.OnPostAsync(token));
            form.Request.QueryString = new(RedirectQuery);
            Assert.IsType<BadRequestResult>(await form.OnGetAsync(token));
            Assert.IsType<BadRequestResult>(await form.OnPostAsync(token));
            form.Request.Scheme = Uri.UriSchemeHttp;
            Assert.IsType<BadRequestResult>(await form.OnGetAsync(token));
            Assert.IsType<BadRequestResult>(await form.OnPostAsync(token));
        }
    }

    /// <summary>Provides a separate in-memory HTTPS request to each page handler.</summary>
    private static T Attach<T>(T page) where T : PageModel
    {
        page.PageContext = new PageContext { HttpContext = new DefaultHttpContext() };
        page.Request.Scheme = Uri.UriSchemeHttps;
        return page;
    }
}
