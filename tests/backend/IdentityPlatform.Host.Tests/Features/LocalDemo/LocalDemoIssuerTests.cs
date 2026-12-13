using System.Net;
using IdentityPlatform.AuthServer.Composition;
using IdentityPlatform.AuthServer.Features.Accounts.Browser;
using IdentityPlatform.AuthServer.Features.Issuer.Credentials;
using IdentityPlatform.AuthServer.Features.Protocol.Administrator;
using IdentityPlatform.Core.Features.Configuration;
using IdentityPlatform.Infrastructure.Features.ProtocolStorage.Administrator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Host.Tests.Features.LocalDemo;

/// <summary>Exercises normal issuer activation and retained account/protocol wiring through its actual composition.</summary>
public sealed class LocalDemoIssuerTests(LocalDemoFixture fixture) : IClassFixture<LocalDemoFixture>
{
    private const string Registration = "PublicRegistration:Enabled", RegistrationKey = "PublicRegistration:Key";
    private const string Recovery = "AccountRecovery:Enabled", Start = "/account/register", Complete = "/account/register/complete";
    private const string Login = "/account/sign-in", Link = "Create an account";
    private const int KeySize = 32;
    private const string AlivePath = "/alive";
    private const string LoginPath = "/account/administrator/browser/login";
    private const string EnrollmentPath = "/account/administrator/enrollment";
    private const string ForeignIdentity = "https://foreign.example/";
    private const string Development = "Development";
    /// <summary>The explicit demo selects B3 accounts and issuer logout while keeping pilot and management routes dormant.</summary>
    [Fact]
    public async Task Given_ValidLocalIssuer_When_Started_Then_BrowserProfileAndLogoutAreActuallyComposed()
    {
        var root = fixture.CreateRoot();
        using (var startup = new StartupContext([]))
        {
            var builder = Create(fixture.IssuerSettings(root));
            await using var app = builder.AddConfigurations().ConfigureServices(startup).Build();
            app.ConfigureApplication(startup);
            await app.StartAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(app.Services.GetRequiredService<BrowserAccountProfile>());
            Assert.NotNull(app.Services.GetRequiredService<IssuerLogoutEnabled>());
            Assert.True(app.Services.GetRequiredService<AdministratorRegistrationPolicy>().IsBrowserSession);
            Assert.False(startup.PilotEnabled);
            using var client = app.GetTestClient();
            client.BaseAddress = new Uri(LocalDemoProfile.Issuer);
            using var alive = await client.GetAsync(AlivePath, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
            using var malformed = await client.GetAsync(LoginPath, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using var enrollment = await client.GetAsync(EnrollmentPath, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, enrollment.StatusCode);
            await app.StopAsync(TestContext.Current.CancellationToken);
        }
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
    }

    /// <summary>Registration requires a working account service even when its dedicated secret is present.</summary>
    [Fact]
    public void Given_RegistrationWithoutRecovery_When_ComposingTheIssuer_Then_StartupFailsClosed()
    {
        using var startup = new StartupContext([]);
        var builder = Create(fixture.IssuerSettings(fixture.CreateRoot()));
        builder.Configuration[Registration] = bool.TrueString;
        builder.Configuration[Recovery] = bool.FalseString;
        builder.Configuration[RegistrationKey] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(KeySize));
        Assert.Throws<InvalidOperationException>(() => builder.AddConfigurations().ConfigureServices(startup));
    }

    /// <summary>Composes all ordinary authenticator forms with the protected issuer while requiring owner proof on direct entry.</summary>
    [Fact]
    public async Task Given_OrdinarySessions_When_OpeningAuthenticatorRoutes_Then_PartialAndAnonymousUsersCannotManageFactors()
    {
        const string Verify = "/account/verify", Manage = "/account/authenticator", Codes = "/account/recovery-codes";
        const string Recover = "/account/recover-authenticator", Query = "?returnUrl=/unexpected";
        using var startup = new StartupContext([]);
        var builder = Create(fixture.IssuerSettings(fixture.CreateRoot()));
        builder.Configuration[Recovery] = bool.TrueString;
        await using var app = builder.AddConfigurations().ConfigureServices(startup).Build();
        app.ConfigureApplication(startup);
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri(LocalDemoProfile.Issuer);
        const string SignIn = "/account/passkey", Keys = "/account/passkeys", Account = "/account";
        using var signIn = await client.GetAsync(SignIn, token);
        Assert.Equal(HttpStatusCode.OK, signIn.StatusCode);
        Assert.True(signIn.Headers.CacheControl?.NoStore);
        using var settings = await client.GetAsync(Keys, token);
        Assert.Equal(HttpStatusCode.Redirect, settings.StatusCode);
        Assert.Equal(Account, settings.Headers.Location?.OriginalString);
        foreach (var path in new[] { Verify, Manage, Codes, Recover })
        {
            using var anonymous = await client.GetAsync(path, token);
            Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
            Assert.Equal(Login, anonymous.Headers.Location?.OriginalString);
            using var redirected = await client.GetAsync(path + Query, token);
            Assert.Equal(HttpStatusCode.BadRequest, redirected.StatusCode);
            using var forged = await client.PostAsync(path, null, token);
            Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        }
        await app.StopAsync(token);
    }

    /// <summary>Checks direct GET, link visibility and rejection of caller-selected destinations on the production route convention.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_SelfServiceReset_When_TheIssuerStarts_Then_OnlyExplicitOptInOffersBothForms(bool enabled)
    {
        const string ResetEnabled = "SelfServiceReset:Enabled", ResetKey = "SelfServiceReset:Key";
        const string Forgot = "/account/forgot-password", Change = "/account/reset-password", ResetLink = "Forgot password?";
        const string Query = "?returnUrl=/unexpected";
        using var startup = new StartupContext([]);
        var builder = Create(fixture.IssuerSettings(fixture.CreateRoot()));
        builder.Configuration[Recovery] = bool.TrueString;
        if (enabled)
        {
            builder.Configuration[ResetEnabled] = bool.TrueString;
            builder.Configuration[ResetKey] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(KeySize));
        }
        await using var app = builder.AddConfigurations().ConfigureServices(startup).Build();
        app.ConfigureApplication(startup);
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri(LocalDemoProfile.Issuer);
        var login = await client.GetStringAsync(Login, token);
        Assert.Equal(enabled, login.Contains(ResetLink, StringComparison.Ordinal));
        foreach (var path in new[] { Forgot, Change })
        {
            using var page = await client.GetAsync(path, token);
            Assert.Equal(enabled ? HttpStatusCode.OK : HttpStatusCode.NotFound, page.StatusCode);
            using var redirected = await client.GetAsync(path + Query, token);
            Assert.Equal(enabled ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound, redirected.StatusCode);
        }
        await app.StopAsync(token);
    }

    /// <summary>Checks direct GET, link visibility and rejection of caller-selected destinations on the production route convention.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Given_OptionalRegistration_When_TheIssuerStarts_Then_OnlyExplicitOptInOffersBothForms(bool enabled)
    {
        const string Query = "?returnUrl=/unexpected";
        using var startup = new StartupContext([]);
        var builder = Create(fixture.IssuerSettings(fixture.CreateRoot()));
        builder.Configuration[Recovery] = bool.TrueString;
        if (enabled)
        {
            builder.Configuration[Registration] = bool.TrueString;
            builder.Configuration[RegistrationKey] = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(KeySize));
        }
        await using var app = builder.AddConfigurations().ConfigureServices(startup).Build();
        app.ConfigureApplication(startup);
        var token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using var client = app.GetTestClient();
        client.BaseAddress = new Uri(LocalDemoProfile.Issuer);
        var login = await client.GetStringAsync(Login, token);
        Assert.Equal(enabled, login.Contains(Link, StringComparison.Ordinal));
        foreach (var path in new[] { Start, Complete })
        {
            using var page = await client.GetAsync(path, token);
            Assert.Equal(enabled ? HttpStatusCode.OK : HttpStatusCode.NotFound, page.StatusCode);
            using var redirected = await client.GetAsync(path + Query, token);
            Assert.Equal(enabled ? HttpStatusCode.BadRequest : HttpStatusCode.NotFound, redirected.StatusCode);
        }
        await app.StopAsync(token);
    }

    /// <summary>Conflicting issuer/callback identities deny before generating any demo material.</summary>
    [Theory]
    [InlineData("Identity:Issuer")]
    [InlineData("Identity:AdministratorProtocol:RedirectUri")]
    public void Given_ConflictingNativeIdentity_When_LocalIssuerIsComposed_Then_StartupFailsBeforePrivateWrites(string key)
    {
        var root = fixture.CreateRoot();
        var settings = fixture.IssuerSettings(root);
        settings[key] = ForeignIdentity;
        using var startup = new StartupContext([]);
        var builder = Create(settings);
        Assert.Equal(LocalDemoProfile.Failure, Assert.Throws<LocalDemoConfigurationException>(() => builder.AddConfigurations().ConfigureServices(startup)).Message);
        Assert.Empty(Directory.EnumerateFileSystemEntries(root));
    }

    /// <summary>Loads the real issuer application parts and substitutes only configuration and HTTP transport.</summary>
    private static WebApplicationBuilder Create(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Development,
            ApplicationName = typeof(IssuerCredentials).Assembly.GetName().Name
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        return builder;
    }
}
