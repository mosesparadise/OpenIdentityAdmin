using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises the native bearer API and its cookie-authenticated browser projection with real provider data.</summary>
[Collection("administrator-bootstrap")]
public sealed class UserDirectoryHttpTests(BootstrapFixture fixture)
{
    private const int PageSize = 1;
    private const int SecondPage = 2;
    private const string Items = "items";
    private const string ExpiresAt = "expiresAt";
    private const string HasMore = "hasMore";
    private const string Page = "page";
    private const string Size = "pageSize";
    private const string Id = "id";
    private const string UserName = "userName";
    private const string Enabled = "enabled";
    private const string NoStore = "no-store";
    private const string Wildcard = "dIR%";
    private const string DecomposedAccent = "dIrE\u0301-";
    private const string InvalidQuery = "?pageSize=101";
    private const string DuplicateQuery = "?search=one&search=two";
    private const string Status = "status";
    private const string UnderscorePrefix = "diR_";
    private const string BracketPrefix = "Dir[";
    private static readonly CompositeFormat QueryFormat = CompositeFormat.Parse("?search={0}&page={1}&pageSize={2}");
    private static readonly string[] ProblemFields = ["type", "title", Status, "correlationId", "traceId"];
    private const string Bearer = "Bearer";
    private static readonly string[] PageFields = [ExpiresAt, HasMore, Items, Page, Size];
    private static readonly string[] RowFields = [Enabled, Id, UserName];

    /// <summary>Matches Identity-normalized literal search and one-row lookahead across both transports without disclosing native private fields.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_NativeAccountsWithoutEnrollment_When_DirectorySearchedAndPaged_Then_ExactEnabledAndDisabledRowsAreReturned(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var ids = await UserDirectoryData.SeedAsync(test.Environment.Issuer.Account);
        foreach (var direct in new[] { true, false })
        {
            await RequireRowAsync(test, direct, Wildcard, PageSize, UserDirectoryData.First, ids, true);
            await RequireRowAsync(test, direct, Wildcard, SecondPage, UserDirectoryData.Second, ids, false);
            await RequireRowAsync(test, direct, UnderscorePrefix, PageSize, UserDirectoryData.Underscore, ids, false);
            await RequireRowAsync(test, direct, BracketPrefix, PageSize, UserDirectoryData.Bracket, ids, false);
            await RequireRowAsync(test, direct, DecomposedAccent, PageSize, UserDirectoryData.Accent, ids, false);
        }
    }

    /// <summary>Same live access credential observes auditor, identity and application grants, and withdrawal of the specific read permission.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_CurrentBearer_When_DirectoryAuthorityChanges_Then_OnlyCurrentPersistedUsersReadGrantsDiscloseData(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var account = test.Environment.Issuer.Account;
        using var anonymous = await test.DirectGetAsync(UserDirectoryData.ApiCollection, authenticated: false);
        await RequireProblemAsync(anonymous, HttpStatusCode.Unauthorized);
        foreach (var role in new[] { GrantCases.Auditor, GrantCases.Identity })
        {
            await GrantState.SetMembershipsAsync(account, role);
            using var allowed = await test.DirectGetAsync(UserDirectoryData.ApiCollection);
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        }
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, UserDirectoryData.ReadGrant);
        await RequireForbiddenAsync(test);
        await GrantState.SetMembershipsAsync(account, GrantCases.Application);
        using var unrelated = await test.DirectGetAsync(ApplicationHttpFixture.ApiCollection);
        Assert.Equal(HttpStatusCode.OK, unrelated.StatusCode);
        await RequireForbiddenAsync(test);
    }

    /// <summary>Rejects ambiguous or excessive selectors in both management paths and caller-supplied browser bearer credentials.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_LiveDirectorySession_When_QueryOrBrowserCredentialIsInvalid_Then_OnlySafeProblemsAreReturned(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        foreach (var query in new[] { InvalidQuery, DuplicateQuery })
        {
            using var direct = await test.DirectGetAsync(UserDirectoryData.ApiCollection + query);
            await RequireProblemAsync(direct, HttpStatusCode.BadRequest);
            using var browser = await test.Browser.GetAsync(UserDirectoryData.BrowserCollection + query, TestContext.Current.CancellationToken);
            await RequireProblemAsync(browser, HttpStatusCode.BadRequest);
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, UserDirectoryData.BrowserCollection);
        request.Headers.Authorization = new AuthenticationHeaderValue(Bearer, UserDirectoryData.Private);
        using var response = await test.Browser.SendAsync(request, TestContext.Current.CancellationToken);
        await RequireProblemAsync(response, HttpStatusCode.BadRequest);
        await GovernedRoleSourceEvidence.RequireOriginalAsync(test);
    }

    /// <summary>A shortened native access-token row bounds the signed credential and both projections; the same token loses access at equality.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_PersistedTokenExpiresEarlier_When_UsersObserved_Then_BothTransportsHonorItsOriginalDeadline(string provider)
    {
        const int remainingSeconds = 20;
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var expiry = DateTimeOffset.FromUnixTimeSeconds(test.Now.ToUnixTimeSeconds() + remainingSeconds);
        Assert.True(expiry < test.AccessExpiresAt);
        var accessId = test.AccessEntryId;
        var tokens = database.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Id == accessId);
        Assert.Equal(1, await tokens.ExecuteUpdateAsync(update => update.SetProperty(row => row.ExpirationDate, expiry.UtcDateTime),
            TestContext.Current.CancellationToken));
        foreach (var direct in new[] { true, false })
        {
            using var response = direct ? await test.DirectGetAsync(UserDirectoryData.ApiCollection) :
                await test.Browser.GetAsync(UserDirectoryData.BrowserCollection, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            Assert.Equal(expiry, json.RootElement.GetProperty(ExpiresAt).GetDateTimeOffset());
        }
        test.Environment.Issuer.Account.Journey.Clock.Now = expiry;
        using var denied = await test.DirectGetAsync(UserDirectoryData.ApiCollection);
        await RequireProblemAsync(denied, HttpStatusCode.Unauthorized);
        using var browser = await test.Browser.GetAsync(UserDirectoryData.BrowserCollection, TestContext.Current.CancellationToken);
        await RequireProblemAsync(browser, HttpStatusCode.Unauthorized);
        Assert.Equal(1, test.Environment.TokenRequests);
    }

    /// <summary>Even an unreturned legacy lookahead with inconsistent native normalization rejects the full observation at both boundaries.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_MalformedLookaheadUsername_When_TheFirstPageIsRead_Then_NoPartialDirectoryIsPublished(string provider)
    {
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider);
        var ids = await UserDirectoryData.SeedAsync(test.Environment.Issuer.Account);
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = ids[UserDirectoryData.Second];
        Assert.Equal(1, await database.Users.Where(user => user.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(user => user.UserName, UserDirectoryData.Private), TestContext.Current.CancellationToken));
        const string firstPage = "?search=dir%25&pageSize=1";
        using var direct = await test.DirectGetAsync(UserDirectoryData.ApiCollection + firstPage);
        await RequireProblemAsync(direct, HttpStatusCode.ServiceUnavailable);
        using var browser = await test.Browser.GetAsync(UserDirectoryData.BrowserCollection + firstPage, TestContext.Current.CancellationToken);
        await RequireProblemAsync(browser, HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>Compares the public page and item shapes with independently seeded opaque IDs and native enabled state.</summary>
    private static async Task RequireRowAsync(ApplicationHttpFixture test, bool direct, string prefix, int page, string name,
        Dictionary<string, string> ids, bool hasMore)
    {
        var search = Uri.EscapeDataString(prefix);
        var query = string.Format(CultureInfo.InvariantCulture, QueryFormat, search, page, PageSize);
        using var response = direct ? await test.DirectGetAsync(UserDirectoryData.ApiCollection + query) :
            await test.Browser.GetAsync(UserDirectoryData.BrowserCollection + query, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(NoStore, response.Headers.CacheControl?.ToString());
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.Equal(PageFields, root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(page, root.GetProperty(Page).GetInt32());
        Assert.Equal(PageSize, root.GetProperty(Size).GetInt32());
        Assert.Equal(hasMore, root.GetProperty(HasMore).GetBoolean());
        Assert.InRange(root.GetProperty(ExpiresAt).GetDateTimeOffset(), test.Now.AddTicks(1), direct ? test.SignedAccessExpiry : test.AccessExpiresAt);
        var row = Assert.Single(root.GetProperty(Items).EnumerateArray());
        Assert.Equal(RowFields, row.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(name, row.GetProperty(UserName).GetString());
        Assert.Equal(ids[name], row.GetProperty(Id).GetString());
        Assert.Equal(name != UserDirectoryData.Second, row.GetProperty(Enabled).GetBoolean());
        Assert.False(root.GetRawText().Contains(UserDirectoryData.Private, StringComparison.Ordinal));
    }

    /// <summary>Checks direct and cookie-backed reads against the very same previously valid sign-in.</summary>
    private static async Task RequireForbiddenAsync(ApplicationHttpFixture test)
    {
        using var direct = await test.DirectGetAsync(UserDirectoryData.ApiCollection);
        await RequireProblemAsync(direct, HttpStatusCode.Forbidden);
        using var browser = await test.Browser.GetAsync(UserDirectoryData.BrowserCollection, TestContext.Current.CancellationToken);
        await RequireProblemAsync(browser, HttpStatusCode.Forbidden);
    }

    /// <summary>Requires finite problem output without rows, request value echoes or transport redirects.</summary>
    internal static async Task RequireProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        const string problem = "application/problem+json";
        Assert.Equal(expected, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal(NoStore, response.Headers.CacheControl?.ToString());
        Assert.Equal(problem, response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal((int)expected, json.RootElement.GetProperty(Status).GetInt32());
        Assert.All(json.RootElement.EnumerateObject(), field => Assert.Contains(field.Name, ProblemFields));
        Assert.False(json.RootElement.GetRawText().Contains(UserDirectoryData.Private, StringComparison.Ordinal));
    }
}
