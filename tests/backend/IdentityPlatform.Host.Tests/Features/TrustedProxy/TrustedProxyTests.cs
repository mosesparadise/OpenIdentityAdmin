using System.Net;
using IdentityPlatform.ServiceDefaults;
using IdentityPlatform.ServiceDefaults.Features.TrustedProxy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace IdentityPlatform.Host.Tests.Features.TrustedProxy;

/// <summary>Exercises the actual service defaults with both product hosting models and an explicit socket peer.</summary>
public sealed class TrustedProxyTests
{
    private const string AllowKey = "AllowedHosts";
    private const string HostName = "issuer.example.test";
    private const string AddressKey = "TrustedProxy:Address";
    private const string AuthorityKey = "TrustedProxy:Authority";
    private const string Automatic = "FORWARDEDHEADERS_ENABLED";
    private const string Enabled = "true";
    private const string IncomingScheme = "http";
    private const string PublicScheme = "https";
    private const string CachePolicy = "no-store";
    private const int ProxyPort = 12345;

    private const string Proxy = "192.0.2.9";
    private const string Authority = "issuer.example.test:8443";
    private const string Client = "198.51.100.8";
    private const string For = "X-Forwarded-For";
    private const string Proto = "X-Forwarded-Proto";

    /// <summary>Checks IPv4, dual-stack sockets and IPv6 before the first application middleware runs.</summary>
    [Theory]
    [InlineData(false, Proxy, Proxy, Client, Authority)]
    [InlineData(true, Proxy, "::ffff:192.0.2.9", Client, Authority)]
    [InlineData(false, "2001:db8::1", "2001:db8::1", "2001:db8::2", HostName)]
    public async Task Given_TrustedHop_When_Forwarding_Then_OnlyValidatedValuesReachApplication(
        bool generic, string proxy, string peer, string client, string authority)
    {
        using var app = Create(generic, Settings(proxy, authority));
        await app.StartAsync(TestContext.Current.CancellationToken);
        var result = await Send(app, context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
            context.Request.Host = new HostString(authority);
            context.Request.Headers[For] = client;
        });
        Assert.Equal(StatusCodes.Status204NoContent, result.Response.StatusCode);
        Assert.Equal(PublicScheme, result.Request.Scheme);
        Assert.Equal(authority, result.Request.Host.Value);
        Assert.Equal(IPAddress.Parse(client), result.Connection.RemoteIpAddress);
        Assert.Equal(0, result.Connection.RemotePort);
        Assert.Equal("Host", Assert.Single(result.Request.Headers.Keys));
    }

    /// <summary>Denies direct requests even with well-formed forwarding data and a matching host.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("192.0.2.10")]
    [InlineData("2001:db8::9")]
    public async Task Given_UntrustedSocket_When_Forwarding_Then_ApplicationNeverRuns(string? peer)
    {
        using var app = Create(false, Settings());
        await app.StartAsync(TestContext.Current.CancellationToken);
        var result = await Send(app, context =>
            context.Connection.RemoteIpAddress = peer is null ? null : IPAddress.Parse(peer));
        AssertRejected(result);
    }

    /// <summary>Denies missing, repeated, chained or competing metadata and alternate authorities.</summary>
    [Theory]
    [InlineData("Host", "different.example.test")]
    [InlineData("Host", HostName)]
    [InlineData("Host", Authority, Authority)]
    [InlineData(Proto, null)]
    [InlineData(Proto, IncomingScheme)]
    [InlineData(Proto, "https,https")]
    [InlineData(Proto, PublicScheme, PublicScheme)]
    [InlineData(For, null)]
    [InlineData(For, "127.1")]
    [InlineData(For, "198.51.100.8:443")]
    [InlineData(For, "198.51.100.8, 192.0.2.9")]
    [InlineData(For, Client, Client)]
    [InlineData("forwarded", "proto=https")]
    [InlineData("X-Real-IP", Client)]
    [InlineData("x-forwarded-HOST", Authority)]
    [InlineData("X-Forwarded-Port", "8443")]
    [InlineData("X-Forwarded-Prefix", "/extra")]
    [InlineData("X-Original-Proto", PublicScheme)]
    public async Task Given_ConflictingHeaders_When_Forwarding_Then_NoRedirectOrCookie(
        string header, string? first, string? second = null)
    {
        using var app = Create(true, Settings());
        await app.StartAsync(TestContext.Current.CancellationToken);
        var result = await Send(app, context =>
        {
            if (first is null)
            {
                context.Request.Headers.Remove(header);
                return;
            }
            context.Request.Headers[header] = second is null ? first : new[] { first, second };
        });
        AssertRejected(result);
    }

    /// <summary>Rejects partial, ambiguous, wildcard and competing settings with a fixed safe diagnostic.</summary>
    [Theory]
    [InlineData("TrustedProxy", "enabled")]
    [InlineData("TrustedProxy:Extra", "on")]
    [InlineData("TrustedProxy:Authority:Unknown", "value")]
    [InlineData(AddressKey, null)]
    [InlineData(AddressKey, "::")]
    [InlineData(AddressKey, "0.0.0.0")]
    [InlineData(AddressKey, "224.0.1.1")]
    [InlineData(AddressKey, "::ffff:192.0.2.9")]
    [InlineData(AddressKey, "ff02::1")]
    [InlineData(AddressKey, "fe80::1%2")]
    [InlineData(AddressKey, "192.0.2.0/24")]
    [InlineData(AuthorityKey, null)]
    [InlineData(AuthorityKey, "issuer.example.test/path")]
    [InlineData(AuthorityKey, "name@issuer.example.test")]
    [InlineData(AuthorityKey, "issuer.example.test:443")]
    [InlineData(AuthorityKey, "issuer.example.test:0")]
    [InlineData(AuthorityKey, "issuer.example.test.")]
    [InlineData(AuthorityKey, "192.0.2.1")]
    [InlineData(AllowKey, "*")]
    [InlineData(AllowKey, "issuer.example.test;another.example.test")]
    [InlineData(Automatic, Enabled)]
    [InlineData("ASPNETCORE_FORWARDEDHEADERS_ENABLED", "True")]
    public void Given_UnsafePolicy_When_Composing_Then_StartupFails(string key, string? value)
    {
        var settings = Settings();
        settings[key] = value;
        var failure = Assert.Throws<TrustedProxyConfigurationException>(() => Create(false, settings));
        Assert.Equal("Invalid trusted proxy configuration.", failure.Message);
    }

    /// <summary>Blocks the automatic framework option even without an explicit proxy policy.</summary>
    [Fact]
    public void Given_AutomaticForwarding_When_ComposingDirectHost_Then_StartupFails()
    {
        var failure = Assert.Throws<TrustedProxyConfigurationException>(() =>
            Create(true, new()
            {
                [Automatic] = Enabled
            }));
        Assert.Equal("Invalid trusted proxy configuration.", failure.Message);
    }

    /// <summary>Builds fresh per-host policy inputs without mutating environment variables.</summary>
    private static Dictionary<string, string?> Settings(string proxy = Proxy, string authority = Authority) => new()
    {
        [AllowKey] = HostName,
        [AddressKey] = proxy,
        [AuthorityKey] = authority,
    };

    /// <summary>Matches the registration order for the API/BFF and minimal issuer/worker.</summary>
    private static IHost Create(bool generic, Dictionary<string, string?> settings)
    {
        if (generic)
        {
            return Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
                .ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(settings))
                .AddPlatformServiceDefaults()
                .ConfigureWebHostDefaults(web => web.UseTestServer().Configure(app => app.Run(Complete)))
                .Build();
        }

        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        builder.AddPlatformServiceDefaults();
        var application = builder.Build();
        application.Run(Complete);
        return application;
    }

    /// <summary>Marks any request reaching the application to distinguish a middleware rejection.</summary>
    private static Task Complete(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }

    /// <summary>Starts with a valid request over a private hop and allows one deliberate variation.</summary>
    private static Task<HttpContext> Send(IHost host, Action<HttpContext> change) =>
        host.GetTestServer().SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(Proxy);
            context.Connection.RemotePort = ProxyPort;
            context.Request.Scheme = IncomingScheme;
            context.Request.Host = new HostString(Authority);
            context.Request.Headers[For] = Client;
            context.Request.Headers[Proto] = PublicScheme;
            change(context);
        }, TestContext.Current.CancellationToken);

    /// <summary>Verifies a terminal denial without any visible authentication effects or address rewrite.</summary>
    private static void AssertRejected(HttpContext context)
    {
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal(CachePolicy, context.Response.Headers.CacheControl.ToString());
        Assert.Equal(0, context.Response.Headers.Location.Count);
        Assert.Equal(0, context.Response.Headers.SetCookie.Count);
        Assert.Equal(IncomingScheme, context.Request.Scheme);
        Assert.Equal(ProxyPort, context.Connection.RemotePort);
    }
}
