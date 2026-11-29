using System.Net;
using IdentityPlatform.Admin.Bff.Features.Documentation;
using IdentityPlatform.Api.Contracts.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Api.Contracts.Tests.Features.Documentation;

/// <summary>Checks that the protected branch owns vendor middleware, assets and selectors without intercepting other application routes.</summary>
public sealed class ProtectedViewerRouteTests
{
    private const string OtherRoute = "/ordinary";
    private const string OtherValue = "ordinary response";
    private const string Selector = "?url=https://untrusted.example.test/contract.json";
    private static readonly string[] Reviewed =
    [
        "/docs/swagger", "/docs/swagger/", "/docs/swagger/index.html", "/docs/swagger/swagger-ui.css", "/docs/swagger/swagger-ui-bundle.js",
        "/docs/scalar", "/docs/scalar/", "/docs/scalar/v1", "/docs/scalar/bff-v1", "/docs/scalar/favicon.svg", "/docs/scalar/scalar.js",
        "/docs/scalar/scalar.aspnetcore.js", "/docs/assets/scalar-bootstrap.js", "/docs/assets/swagger.js", "/docs/assets/theme.css",
        "/openapi/v1.json", "/openapi/bff-v1.json"
    ];
    private static readonly string[] Unknown =
    [
        "/docs", "/docs/scalar/other", "/docs/scalar/SCALAR.JS", "/docs/swagger/oauth2-redirect.html",
        "/docs/swagger/swagger-ui-standalone-preset.js", "/docs/assets/extra.css", "/openapi/unfiltered.json"
    ];

    /// <summary>Every known target rejects a query before serving content, while out-of-inventory vendor files and documents remain absent.</summary>
    [Fact]
    public async Task Given_ProtectedViewers_When_DocumentationTargetsAreRequested_Then_OnlyExactReviewedRequestsReachDispatch()
    {
        var builder = ContractFixtureConfiguration.CreateBuilder(browserSurface: true, realHttps: false);
        builder.Services.AddSingleton(TimeProvider.System);
        await using var app = builder.Build();
        app.UseProtectedDocumentation();
        app.MapGet(OtherRoute, () => OtherValue);
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = app.GetTestClient();
        foreach (var target in Reviewed)
        {
            using var response = await client.GetAsync(target + Selector, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
        foreach (var target in Unknown)
        {
            using var response = await client.GetAsync(target, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
        Assert.Equal(OtherValue, await client.GetStringAsync(OtherRoute, TestContext.Current.CancellationToken));
    }
}
