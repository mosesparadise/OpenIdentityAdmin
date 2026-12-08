using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Accounts.RolePermissions;
using IdentityPlatform.Infrastructure.Features.Identity.Journeys;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace IdentityPlatform.Host.Tests.Features.Accounts;

/// <summary>Exercises native issuer request framing and the review receipt without granting any database authority.</summary>
public sealed class RolePermissionIssuerFormTests
{
    private const string Handle = "0123456789abcdef0123456789abcdef";
    private const string Other = "abcdef0123456789abcdef0123456789";
    private const string User = "synthetic-user";
    private const string Session = "synthetic-session";
    private const string OtherSession = "synthetic-second-session";
    private const string Path = "/account/administrator/roles/permissions/confirm";
    private const string Origin = "https://issuer.example.test";
    private const string Workspace = "https://workspace.example.test/";
    private const string OtherOrigin = "https://workspace.example.test";
    private const string Token = "__RequestVerificationToken";
    private const string Password = "Password";
    private const string Code = "Code";
    private const string Review = "Review";
    private const string Intent = "Intent";
    private const string Action = "Action";
    private const string Confirm = "Confirm";
    private const string Cancel = "Cancel";
    private const string Synthetic = "synthetic-form-value";
    private const string Digits = "001234";
    private const string Query = "?Intent=";
    private const string Form = "application/x-www-form-urlencoded";
    private const string Permission = "Permission";
    private const string Root = "/";

    /// <summary>One reviewed command cannot authorize a second handle or native session, even for the same account.</summary>
    [Fact]
    public void Given_IssuerReview_When_HandleOrSessionChanges_Then_ReceiptIsRejected()
    {
        var protector = new RolePermissionReview(new EphemeralDataProtectionProvider());
        var original = new JourneySessionCandidate(User, Session);
        var receipt = protector.Issue(Handle, original);
        Assert.True(protector.Matches(receipt, Handle, original));
        Assert.False(protector.Matches(receipt, Other, original));
        Assert.False(protector.Matches(receipt, Handle, new(User, OtherSession)));
        Assert.False(protector.Matches(Synthetic, Handle, original));
    }

    /// <summary>Accepts only the canonical literal query and rejects extra selectors before querying issuer state.</summary>
    [Theory]
    [InlineData(Query + Handle, true)]
    [InlineData("?intent=" + Handle, false)]
    [InlineData(Query + Handle + "&Intent=" + Other, false)]
    [InlineData(Query + "0123456789ABCDEF0123456789ABCDEF", false)]
    public async Task Given_ReviewNavigation_When_ReadingLocator_Then_OnlyTheExactSingleHandleIsAccepted(string query, bool valid)
    {
        var http = Context(HttpMethods.Get);
        http.Request.QueryString = new(query);
        Assert.Equal(valid ? Handle : null, await RolePermissionRequest.ReadAsync(http));
    }

    /// <summary>A cancellation has no credential fields, even when posted to the correct issuer origin.</summary>
    [Fact]
    public async Task Given_Cancellation_When_CredentialsAreAlsoPosted_Then_TheFormIsRejected()
    {
        var http = Context(HttpMethods.Post);
        var fields = Fields(Cancel);
        http.Request.Form = new FormCollection(fields);
        var cancellation = await RolePermissionRequest.FormAsync(http, new(Origin + Root, Workspace));
        Assert.NotNull(cancellation);
        Assert.Null(cancellation.Password);
        fields.Add(Password, Synthetic);
        fields.Add(Code, Digits);
        http.Request.Form = new FormCollection(fields);
        Assert.Null(await RolePermissionRequest.FormAsync(http, new(Origin + Root, Workspace)));
    }

    /// <summary>Only the issuer-origin confirmation with no client-selected target reaches the credential verifier.</summary>
    [Fact]
    public async Task Given_Confirmation_When_OriginOrSelectionChanges_Then_TheFormIsRejected()
    {
        var http = Context(HttpMethods.Post);
        var fields = Fields(Confirm);
        fields.Add(Password, Synthetic);
        fields.Add(Code, Digits);
        http.Request.Form = new FormCollection(fields);
        var profile = new BrowserAccountProfile(Origin + Root, Workspace);
        Assert.NotNull(await RolePermissionRequest.FormAsync(http, profile));
        http.Request.Headers.Origin = OtherOrigin;
        Assert.Null(await RolePermissionRequest.FormAsync(http, profile));
        http.Request.Headers.Origin = Origin;
        fields.Add(Permission, Synthetic);
        http.Request.Form = new FormCollection(fields);
        Assert.Null(await RolePermissionRequest.FormAsync(http, profile));
    }

    /// <summary>Creates an HTTPS issuer request independent of host-header routing or cookies.</summary>
    private static DefaultHttpContext Context(string method)
    {
        var http = new DefaultHttpContext();
        http.Request.Scheme = Uri.UriSchemeHttps;
        http.Request.Method = method;
        http.Request.Path = Path;
        http.Request.ContentType = Form;
        http.Request.Headers.Origin = Origin;
        return http;
    }

    /// <summary>Creates the exact common fields; native antiforgery validation is exercised by provider HTTP acceptance.</summary>
    private static Dictionary<string, StringValues> Fields(string action) => new()
    {
        [Action] = action,
        [Intent] = Handle,
        [Review] = Synthetic,
        [Token] = Synthetic
    };
}
