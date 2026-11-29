using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Identity.Permissions;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Exercises the authenticated, read-only Scalar and Swagger UI readers against both real service and database boundaries.</summary>
[Collection("administrator-bootstrap")]
[Trait("Category", "Browser")]
[Trait("BrowserStory", "BrowserProtection")]
public sealed class ProtectedViewerBrowserTests(BootstrapFixture fixture)
{
    private const string Scalar = "/docs/scalar/";
    private const string Swagger = "/docs/swagger/index.html";
    private const string ContractLabel = "Contract";
    private const string ApiVersion = "v1";
    private const string BrowserOption = "Browser BFF v1";
    private const string AdminOption = "Downstream Admin API v1";
    private const string ReadStatus = "async path => (await fetch(path, {cache:'no-store'})).status";
    private const string WriteGrant = "applications.write";
    private const string CacheControl = "cache-control";
    private const string NoStore = "no-store";
    private const string BrowserList = "List applications through the current browser session";
    private const string AdminList = "List registered applications";
    private const string Create = "Create a managed application and return its generated secret once";
    private static readonly string[] ProtectedPaths = [Scalar, Swagger, "/docs/scalar/scalar.js", "/docs/swagger/swagger-ui-bundle.js",
        "/docs/swagger/swagger-ui.css", "/docs/assets/theme.css", "/docs/assets/swagger.js", "/openapi/v1.json", "/openapi/bff-v1.json"];
    private static readonly string[] Unpublished = ["/docs/swagger/swagger-ui-standalone-preset.js", "/openapi/v2.json"];
    private static readonly Regex Interactive = new("^(Authorize|Try it out|Execute|Test Request)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Reads both versioned contracts in each viewer, removes the real reader's write grant, then reaches its original local ticket expiry.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AuthenticatedViewer_When_GrantsAndTicketExpire_Then_BothReadersReflectAuthorityAndDenyDirectAssets(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, applications: true, protectedDocuments: true);
            await using var browser = await BrowserSession.CreateAsync();
            var page = await browser.Context.NewPageAsync();
            var origin = environment.Profile.ClientUri;
            await RequireDeniedAsync(page, origin);
            await BrowserHttpsJourney.SignInAsync(environment, page);
            var external = new ConcurrentQueue<bool>();
            page.Request += (_, request) =>
            {
                var address = new Uri(request.Url);
                if ((address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps) &&
                    Uri.Compare(address, origin, UriComponents.SchemeAndServer, UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) != 0)
                {
                    external.Enqueue(true);
                }
            };
            foreach (var path in Unpublished)
            {
                Assert.Equal(StatusCodes.Status404NotFound, await page.EvaluateAsync<int>(ReadStatus, path));
            }
            await ReadBothAsync(page, origin, canCreate: true);
            await using (var scope = environment.Issuer.Account.CreateScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                var roles = database.UserRoles.Where(row => row.UserId == environment.Issuer.Account.ActorId).Select(row => row.RoleId);
                Assert.True(await database.RoleClaims.Where(row => roles.Contains(row.RoleId) &&
                    row.ClaimType == AdministratorPermissions.ClaimType && row.ClaimValue == WriteGrant).ExecuteDeleteAsync(TestContext.Current.CancellationToken) > 0);
            }
            await ReadBothAsync(page, origin, canCreate: false);
            await using var tickets = environment.Client.Services.CreateAsyncScope();
            var expiry = await tickets.ServiceProvider.GetRequiredService<AdminSessionDbContext>().Set<AdminSessionTicket>()
                .Select(row => row.IdleExpiresAt).SingleAsync(TestContext.Current.CancellationToken);
            environment.Issuer.Account.Journey.Clock.Now = new DateTimeOffset(expiry, TimeSpan.Zero);
            await RequireDeniedAsync(page, origin);
            Assert.Empty(external);
            Assert.Equal(1, environment.TokenRequests);
        });

    /// <summary>Requests the HTML, local program and style assets, and versioned documents under the current browser cookie.</summary>
    private static async Task RequireDeniedAsync(IPage page, Uri origin)
    {
        foreach (var path in ProtectedPaths)
        {
            var response = await page.GotoAsync(new Uri(origin, path).AbsoluteUri);
            Assert.Equal(StatusCodes.Status401Unauthorized, response!.Status);
            Assert.Equal(NoStore, response.Headers[CacheControl]);
        }
    }

    /// <summary>Switches surfaces using each vendor's actual selector after the default browser document has rendered.</summary>
    private static async Task ReadBothAsync(IPage page, Uri origin, bool canCreate)
    {
        foreach (var viewer in new[] { Scalar, Swagger })
        {
            var response = await page.GotoAsync(new Uri(origin, viewer).AbsoluteUri);
            Assert.Equal(StatusCodes.Status200OK, response!.Status);
            Assert.Equal(NoStore, response.Headers[CacheControl]);
            await RequireOperationsAsync(page, BrowserList, canCreate);
            if (viewer == Swagger)
            {
                await page.GetByLabel(ContractLabel, new()
                {
                    Exact = true
                }).SelectOptionAsync(ApiVersion);
            }
            else
            {
                await page.GetByRole(AriaRole.Button, new()
                {
                    Name = BrowserOption,
                    Exact = true
                }).ClickAsync();
                await page.GetByRole(AriaRole.Option, new()
                {
                    Name = AdminOption,
                    Exact = true
                }).ClickAsync();
            }
            await RequireOperationsAsync(page, AdminList, canCreate);
        }
    }

    /// <summary>Waits for a surface-specific positive read before checking whether the same rendered document still exposes a write.</summary>
    private static async Task RequireOperationsAsync(IPage page, string list, bool canCreate)
    {
        await page.GetByText(list, new()
        {
            Exact = true
        }).First.WaitForAsync();
        var create = page.GetByText(Create, new()
        {
            Exact = true
        });
        if (canCreate)
        {
            await create.First.WaitForAsync();
        }
        else
        {
            Assert.Equal(0, await create.CountAsync());
        }
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new()
        {
            NameRegex = Interactive
        }).CountAsync());
    }
}
