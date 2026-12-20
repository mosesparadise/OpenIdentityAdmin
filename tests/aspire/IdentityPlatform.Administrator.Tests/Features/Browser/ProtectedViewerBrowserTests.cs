using System.Collections.Concurrent;
using System.Text.Json;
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
    private const string ScalarLabel = "Scalar";
    private const string SwaggerLabel = "Swagger UI";
    private const string ContractLabel = "Contract";
    private const string ApiVersion = "v1";
    private const string BrowserVersion = "bff-v1";
    private const string BrowserOption = "Browser BFF v1";
    private const string AdminOption = "Downstream Admin API v1";
    private const string ReadStatus = "async path => (await fetch(path, {cache:'no-store'})).status";
    private const string WriteGrant = "applications.write";
    private const string PreapproveGrant = "applications.preapprove", Consent = "/{id}/consent-policy";
    private const string CacheControl = "cache-control";
    private const string NoStore = "no-store";
    private const string BrowserList = "List applications through the current browser session";
    private const string AdminList = "List registered applications";
    private const string Sidebar = ".t-doc__sidebar";
    private const string BrowserDocument = "/openapi/bff-v1.json";
    private const string AdminDocument = "/openapi/v1.json";
    private static readonly string[] AccessOperations = ["/key-inventory", "/configuration-health", "/configuration-health/{id}/evaluations", "/audit-events", "/authorizations", "/authorizations/{id}/revoke", "/tokens", "/sessions", "/subject-revocations"];
    private const string BrowserCollection = "/bff/api/v1/applications";
    private const string AdminCollection = "/api/v1/applications";
    private const string Paths = "paths";
    private const string Get = "get";
    private const string Post = "post", Delete = "delete", DeleteGrant = "users.delete";
    private const string ApiUser = "/api/v1/users/{id}", BrowserUser = "/bff/api/v1/users/{id}";
    private const string Summary = "summary";
    private const string Tags = "tags";
    private static readonly System.Text.CompositeFormat EndpointSelector = System.Text.CompositeFormat.Parse("ul.endpoints a.endpoint[href$='/{0}{1}']");
    private const string Slash = "/";
    private const string SwaggerGet = ".opblock.opblock-get";
    private const string SwaggerToggle = ".opblock-summary-control";
    private const string SuccessRow = "tr.response[data-code='200'] .response-col_status";
    private const string Responses = "Responses";
    private const string Expanded = "aria-expanded";
    private const string CollapsedState = "false";
    private const string ExpandedState = "true";
    private const string SuccessStatus = "200";
    private const string ReadMethod = "GET";
    private const string WriteMethod = "POST";
    private const string Create = "Create a managed application and return its generated secret once";
    private static readonly string[] ProtectedPaths = [Scalar, Swagger, "/docs/scalar/scalar.js", "/docs/swagger/swagger-ui-bundle.js",
        "/docs/swagger/swagger-ui.css", "/docs/assets/theme.css", "/docs/assets/swagger.js", "/openapi/v1.json", "/openapi/bff-v1.json"];
    private static readonly string[] Unpublished = ["/docs/swagger/swagger-ui-standalone-preset.js", "/openapi/v2.json"];
    private static readonly Regex Interactive = new("^(Authorize|Try it out|Execute|Test Request)$", RegexOptions.IgnoreCase);

    /// <summary>Reads both versioned contracts in each viewer, removes the real reader's write grant, then reaches its original local ticket expiry.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public Task Given_AuthenticatedViewer_When_GrantsAndTicketExpire_Then_BothReadersReflectAuthorityAndDenyDirectAssets(string provider) =>
        AdministratorBrowserEvidence.RunAsync(async () =>
        {
            await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, protectedDocuments: true);
            await using var browser = await BrowserSession.CreateAsync();
            var page = await browser.Context.NewPageAsync();
            var origin = environment.Profile.ClientUri;
            await RequireDeniedAsync(page, origin);
            // Keep the fixture time aligned while allowing the viewer to schedule updates as time advances.
            await page.Clock.SetSystemTimeAsync(environment.Issuer.Account.Journey.Clock.Now.UtcDateTime);
            await BrowserHttpsJourney.SignInAsync(environment, page, workspace: true);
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
            var writeTags = new Dictionary<string, string>(StringComparer.Ordinal);
            await ReadBothAsync(page, origin, writeTags, canCreate: true);
            await using (var scope = environment.Issuer.Account.CreateScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
                var roles = database.UserRoles.Where(row => row.UserId == environment.Issuer.Account.ActorId).Select(row => row.RoleId);
                const int RemovedOperations = 3;
                Assert.Equal(RemovedOperations, await database.RoleClaims.Where(row => roles.Contains(row.RoleId) &&
                    row.ClaimType == AdministratorPermissions.ClaimType && (row.ClaimValue == WriteGrant || row.ClaimValue == DeleteGrant || row.ClaimValue == PreapproveGrant))
                    .ExecuteDeleteAsync(TestContext.Current.CancellationToken));
            }
            await ReadBothAsync(page, origin, writeTags, canCreate: false);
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
    private static async Task ReadBothAsync(IPage page, Uri origin, Dictionary<string, string> writeTags, bool canCreate)
    {
        foreach (var viewer in new[] { Scalar, Swagger })
        {
            using var documents = new ViewerDocumentResponses(page, new Uri(origin, BrowserDocument), new Uri(origin, AdminDocument));
            var response = await OpenWorkspaceViewerAsync(page, origin, viewer);
            Assert.Equal(StatusCodes.Status200OK, response!.Status);
            Assert.Equal(NoStore, response.Headers[CacheControl]);
            await RequireOperationsAsync(page, viewer, documents, writeTags, browser: true, canCreate);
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
            await RequireOperationsAsync(page, viewer, documents, writeTags, browser: false, canCreate);
        }
    }

    /// <summary>Follows the authenticated workspace link and waits for its same-origin HTML response.</summary>
    private static async Task<IResponse> OpenWorkspaceViewerAsync(IPage page, Uri origin, string viewer)
    {
        await page.GotoAsync(new Uri(origin, Slash).AbsoluteUri);
        var link = page.GetByRole(AriaRole.Link, new()
        {
            Name = viewer == Scalar ? ScalarLabel : SwaggerLabel,
            Exact = true
        });
        var target = new Uri(origin, viewer).AbsoluteUri;
        return await page.RunAndWaitForResponseAsync(() => link.ClickAsync(),
            response => response.Request.IsNavigationRequest && response.Url == target);
    }

    /// <summary>Requires the same management capabilities in the actual Scalar and Swagger documents.</summary>
    private static void RequireAccess(JsonElement paths, bool browser)
    {
        const string api = "/api/v1", proxy = "/bff/api/v1";
        const string authority = "/audit-events/session-access";
        Assert.Equal(!browser, paths.TryGetProperty((browser ? proxy : api) + authority, out _));
        foreach (var operation in AccessOperations)
        {
            Assert.True(paths.TryGetProperty((browser ? proxy : api) + operation, out _));
        }
    }

    /// <summary>Waits for a surface-specific positive read before checking whether the same rendered document still exposes a write.</summary>
    private static async Task RequireOperationsAsync(IPage page, string viewer, ViewerDocumentResponses documents, Dictionary<string, string> writeTags, bool browser, bool canCreate)
    {
        var list = browser ? BrowserList : AdminList;
        var collection = browser ? BrowserCollection : AdminCollection;
        using var document = await documents.ReadAsync(browser);
        var root = document.RootElement;
        var paths = root.GetProperty(Paths);
        const string access = "/{id}/access-policy";
        RequireAccess(paths, browser);
        Assert.Equal(canCreate, paths.TryGetProperty(collection + Consent, out _));
        Assert.Equal(canCreate, paths.TryGetProperty(collection + access, out _));
        Assert.Equal(canCreate, paths.GetProperty(browser ? BrowserUser : ApiUser).TryGetProperty(Delete, out _));
        var item = paths.GetProperty(collection);
        var read = item.GetProperty(Get);
        Assert.Equal(list, read.GetProperty(Summary).GetString());
        Assert.Equal(canCreate, item.TryGetProperty(Post, out var write));
        if (canCreate)
        {
            Assert.Equal(Create, write.GetProperty(Summary).GetString());
            writeTags[collection] = write.GetProperty(Tags)[0].GetString()!;
        }
        if (viewer == Scalar)
        {
            await page.GetByRole(AriaRole.Button, new()
            {
                Name = browser ? BrowserOption : AdminOption,
                Exact = true
            }).WaitForAsync();
            await RequireScalarEntryAsync(page, read.GetProperty(Tags)[0].GetString()!, ReadMethod, collection, expected: true);
            await RequireScalarEntryAsync(page, writeTags[collection], WriteMethod, collection, expected: canCreate);
        }
        else
        {
            await Assertions.Expect(page.GetByLabel(ContractLabel, new()
            {
                Exact = true
            })).ToHaveValueAsync(browser ? BrowserVersion : ApiVersion);
            await OpenSwaggerReadAsync(page, list);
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
        }
        Assert.Equal(0, await page.GetByRole(AriaRole.Button, new()
        {
            NameRegex = Interactive
        }).CountAsync());
    }

    /// <summary>Opens the selected surface's actual GET operation and reads its documented success response.</summary>
    private static async Task OpenSwaggerReadAsync(IPage page, string summary)
    {
        var operation = page.Locator(SwaggerGet).Filter(new()
        {
            Has = page.GetByText(summary, new()
            {
                Exact = true
            })
        });
        var toggle = operation.Locator(SwaggerToggle);
        await toggle.WaitForAsync();
        Assert.Equal(CollapsedState, await toggle.GetAttributeAsync(Expanded));
        await toggle.ClickAsync();
        Assert.Equal(ExpandedState, await toggle.GetAttributeAsync(Expanded));
        await operation.GetByRole(AriaRole.Heading, new()
        {
            Name = Responses,
            Exact = true
        }).WaitForAsync();
        Assert.Equal(SuccessStatus, await operation.Locator(SuccessRow).InnerTextAsync());
    }

    /// <summary>Checks the real method and exact path in Scalar's overview for the operation's original tag.</summary>
    private static async Task RequireScalarEntryAsync(IPage page, string tag, string method, string collection, bool expected)
    {
        var links = page.Locator(ScalarEndpoint(method, collection));
        var entry = links.Filter(new()
        {
            Visible = true
        }).First;
        if (!await entry.IsVisibleAsync())
        {
            var group = page.Locator(Sidebar).GetByText(tag, new()
            {
                Exact = true
            });
            if (expected || await group.CountAsync() > 0)
            {
                await group.ClickAsync();
            }
        }
        if (expected)
        {
            await entry.WaitForAsync();
            var label = string.Concat((await entry.InnerTextAsync()).Where(character => !char.IsWhiteSpace(character)));
            Assert.Equal(method + collection, label, ignoreCase: true);
            await entry.ClickAsync();
            await page.WaitForURLAsync(url => new Uri(url).Fragment.EndsWith(Slash + method + collection, StringComparison.Ordinal));
        }
        else
        {
            Assert.Equal(0, await links.CountAsync());
        }
    }

    /// <summary>Scalar's overview identifies each same-document endpoint link by the upper-case method and exact path.</summary>
    private static string ScalarEndpoint(string method, string collection) => string.Format(System.Globalization.CultureInfo.InvariantCulture, EndpointSelector, method, collection);
}
