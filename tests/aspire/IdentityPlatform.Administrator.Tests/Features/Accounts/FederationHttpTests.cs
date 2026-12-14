using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static IdentityPlatform.Administrator.Tests.Features.Accounts.AuthenticatorEvidence;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Uses real HTTPS, issuer forms, durable state and native authentication across both provider profiles.</summary>
[Collection("administrator-bootstrap")]
public sealed class FederationHttpTests(BootstrapFixture fixture)
{
    private const string InvalidSignature = "signature", Expired = "expired";
    private const string Original = "subject-A";
    private const string Other = "subject-a";
    private const string Untrusted = "?issuer=https://other.invalid";
    private const string DuplicateIssuer = "&iss=other";
    private const string InvalidIssuer = "issuer";
    private const string InvalidAudience = "audience";
    private const string InvalidNonce = "nonce";
    private const int KeyLength = 64;
    private const string Start = "/account/external", Review = "Review", Begin = "Begin", Login = "login";
    private const string Changed = "External sign-in settings updated", Failed = "We could not complete this request.";

    /// <summary>Checks login isolation, identity matching and explicit two-proof management with one-use responses.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnEnrolledOwner_When_LinkingThenSigningIn_Then_OnlyTheExactSubjectAndFreshAppAreAccepted(string provider)
    {
        await using var external = new ExternalProvider();
        await external.StartAsync();
        var fault = new AccountEditorAuditFault();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true,
            clock: new FactorClock(TimeProvider.System), configureIssuer: services =>
            {
                external.Configure(services);
                services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault));
            });
        var id = await OrdinarySessionCandidates.SeedAsync(host, Owner);
        var issuer = host.Profile.Issuer;
        using var browser = new OrdinarySessionBrowser(issuer, issuer);
        await browser.SignInAsync(Owner, Credential);
        var (seed, setup) = await SetupAsync(browser, Manage);
        await ChangeAsync(browser, Manage, setup);
        var second = Fresh(seed, setup[Code]);
        Assert.True(await FinishAsync(browser, await BeginAsync(browser), second));
        var third = Fresh(seed, setup[Code], second);
        var callback = await RedirectAsync(browser, Begin);
        var review = await ReadAsync(browser, callback);
        await RequireRollbackAsync(browser, review, third, fault);
        await SubmitAsync(browser, review, third, true);
        await browser.RequireAnonymousAsync();
        await RequireLinkAsync(host, id);
        await browser.RequireStatusAsync(callback, HttpStatusCode.BadRequest);
        Assert.Equal(1, external.Requests);
        await RequireAdmissionAsync(browser, external, issuer, Fresh(seed, setup[Code], second, third));
        await RequireCollisionAsync(host, id);
    }

    /// <summary>Even a second owner with a confirmed matching mailbox and both local proofs cannot take the same provider subject.</summary>
    private static async Task RequireCollisionAsync(BrowserHttpsFixture host, string original)
    {
        const string Competitor = "ordinary.second";
        await OrdinarySessionCandidates.SeedAsync(host, Competitor);
        using var browser = new OrdinarySessionBrowser(host.Profile.Issuer, host.Profile.Issuer);
        await browser.SignInAsync(Competitor, Credential);
        var (seed, setup) = await SetupAsync(browser, Manage);
        await ChangeAsync(browser, Manage, setup);
        var second = Fresh(seed, setup[Code]);
        Assert.True(await FinishAsync(browser, await BeginAsync(browser, name: Competitor), second));
        var review = await ReadAsync(browser, await RedirectAsync(browser, Begin));
        await SubmitAsync(browser, review, Fresh(seed, setup[Code], second), false);
        await browser.RequireHomeAsync(Competitor);
        await RequireLinkAsync(host, original);
    }

    /// <summary>Rolls back the native login, used app code and stamp change if their audit write fails.</summary>
    private static async Task RequireRollbackAsync(OrdinarySessionBrowser browser, Dictionary<string, string> review,
        string third, AccountEditorAuditFault fault)
    {
        const string Added = "OrdinaryFederationLinked";
        using var missing = await browser.PostAsync(Start, new(review)
        {
            [Code] = third,
            [Password] = string.Empty
        });
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(missing, Failed));
        await SubmitAsync(browser, new(review), string.Empty, false);
        await browser.RequireHomeAsync(Owner);
        fault.ArmedEvent = Added;
        using var result = await browser.PostAsync(Start, new(review)
        {
            [Code] = third,
            [Password] = Credential
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, result.StatusCode);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        await browser.RequireHomeAsync(Owner);
    }

    /// <summary>Checks browser isolation, same-email subject substitution and replay without reusing any password challenge.</summary>
    private static async Task RequireAdmissionAsync(OrdinarySessionBrowser browser, ExternalProvider external, Uri issuer, string fourth)
    {
        external.Subject = Other;
        var other = await ReadAsync(browser, await RedirectAsync(browser, Login));
        await SubmitAsync(browser, other, fourth, false, login: true);
        external.Subject = Original;
        var login = await ReadAsync(browser, await RedirectAsync(browser, Login));
        Assert.Equal(other[Review].Length, login[Review].Length);
        using var foreign = new OrdinarySessionBrowser(issuer, issuer);
        var transfer = await foreign.FormAsync(Start);
        transfer[Review] = login[Review];
        transfer[Code] = fourth;
        using var denied = await foreign.PostAsync(Start, transfer);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        await foreign.RequireAnonymousAsync();
        await browser.RequireRedirectAsync(Recover, OrdinarySessionBrowser.Login);
        await SubmitAsync(browser, login, fourth, true, login: true);
        await browser.RequireHomeAsync(Owner);
        await SubmitAsync(browser, login, fourth, false, login: true);
    }

    /// <summary>Rejects substituted issuer, audience, nonce and front-channel issuer before a review can be created.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_AnExternalChallenge_When_IdentityValidationFails_Then_NoLocalProofIsIssued(string provider)
    {
        await using var external = new ExternalProvider();
        await external.StartAsync();
        await using var host = await BrowserHttpsFixture.CreateAsync(fixture, provider, recovery: true,
            clock: new FactorClock(TimeProvider.System), configureIssuer: external.Configure);
        var issuer = host.Profile.Issuer;
        using var browser = new OrdinarySessionBrowser(issuer, issuer);
        await browser.RequireStatusAsync(Start + Untrusted, HttpStatusCode.BadRequest);
        foreach (var invalid in new[] { InvalidIssuer, InvalidAudience, InvalidNonce, InvalidSignature, Expired })
        {
            external.Invalid = invalid;
            var callback = await RedirectAsync(browser, Login);
            await browser.RequireStatusAsync(callback + DuplicateIssuer, HttpStatusCode.BadRequest);
            await browser.RequireStatusAsync(callback, HttpStatusCode.BadRequest);
            await browser.RequireAnonymousAsync();
        }
        Assert.Equal(5, external.Requests);
    }

    /// <summary>Inspects only the opaque persisted identifier without disclosing external claims.</summary>
    private static async Task RequireLinkAsync(BrowserHttpsFixture host, string id)
    {
        await using var scope = host.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var row = await db.Set<IdentityUserLogin<string>>().AsNoTracking().SingleAsync(item => item.UserId == id, Token);
        Assert.Equal(KeyLength, row.ProviderKey.Length);
    }

    /// <summary>Follows the single provider redirect in an isolated browser without recording protocol fields.</summary>
    private static async Task<string> RedirectAsync(OrdinarySessionBrowser browser, string intent)
    {
        const string Settings = "/account/external?manage=1";
        var form = await browser.FormAsync(intent == Begin ? Settings : Start);
        form[Begin] = intent;
        using var departure = await browser.PostAsync(Start, form);
        Assert.Equal(HttpStatusCode.Redirect, departure.StatusCode);
        using var client = IssuerEnvironment.CreateBrowserClient(new CookieContainer(), autoRedirect: false);
        using var arrival = await client.GetAsync(departure.Headers.Location, Token);
        Assert.Equal(HttpStatusCode.Redirect, arrival.StatusCode);
        return arrival.Headers.Location!.PathAndQuery;
    }

    /// <summary>Reads only form-bound continuation fields. No browser authentication is assumed.</summary>
    private static async Task<Dictionary<string, string>> ReadAsync(OrdinarySessionBrowser browser, string path)
    {
        var html = await browser.SetupAsync(path);
        Assert.False(html.Contains(Failed, StringComparison.Ordinal));
        return new()
        {
            [OrdinarySessionBrowser.Proof] = IssuerEnvironment.InputValue(html, OrdinarySessionBrowser.Proof),
            [Review] = IssuerEnvironment.InputValue(html, Review)
        };
    }

    /// <summary>Asserts exact publication behavior without reporting cookies, requests or private results.</summary>
    private static async Task SubmitAsync(OrdinarySessionBrowser browser, Dictionary<string, string> fields,
        string code, bool accepted, bool login = false)
    {
        fields[Code] = code;
        if (!login)
        {
            fields[Password] = Credential;
        }
        using var result = await browser.PostAsync(Start, fields);
        if (login && accepted)
        {
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
            Assert.Equal(OrdinarySessionBrowser.Home, result.Headers.Location?.OriginalString);
            return;
        }
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.True(await OrdinarySessionBrowser.ContainsAsync(result, accepted ? Changed : Failed));
    }
}
