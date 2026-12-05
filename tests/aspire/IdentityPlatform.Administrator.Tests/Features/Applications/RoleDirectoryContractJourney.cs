using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Checks the operations advertised by the protected documents against the same live credentials and native roles.</summary>
internal static class RoleDirectoryContractJourney
{
    internal const string RoleRead = "roles.read", RoleWrite = "roles.write";
    internal const string ApiPath = "/api/v1/roles", BrowserPath = "/bff/api/v1/roles";
    private const string First = "Team%Alpha", Second = "Team%Beta ", Decoy = "TeamXAlpha", Auditor = "Auditor";
    private const string PageOne = "?search=tEAm%25&pageSize=1", PageTwo = PageOne + "&page=2", AuditQuery = "?search=aUDiToR";
    private const string Items = "items", More = "hasMore", Id = "id", Name = "name", Reserved = "reserved";
    private static readonly string[] Fields = [Id, Name, Reserved];

    /// <summary>Exercises both transports when the live documentary grant is present and after it is withdrawn in favor of role write and user read.</summary>
    internal static async Task VerifyAsync(ApplicationHttpFixture test, string[] allowed)
    {
        if (allowed.Contains(RoleWrite))
        {
            using var api = await test.DirectGetAsync(ApiPath);
            await UserDirectoryHttpTests.RequireProblemAsync(api, HttpStatusCode.Forbidden);
            using var browser = await test.Browser.GetAsync(BrowserPath, TestContext.Current.CancellationToken);
            await UserDirectoryHttpTests.RequireProblemAsync(browser, HttpStatusCode.Forbidden);
        }
        if (!allowed.Contains(RoleRead))
        {
            return;
        }
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var roles = new[] { First, Second, Decoy }.Select(name => new IdentityRole(name) { NormalizedName = name.ToUpperInvariant() }).ToArray();
        database.Roles.AddRange(roles);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        foreach (var direct in new[] { true, false })
        {
            await RequireAsync(test, direct, PageOne, First, roles[0].Id, more: true);
            await RequireAsync(test, direct, PageTwo, Second, roles[1].Id, more: false);
            await RequireAsync(test, direct, AuditQuery, Auditor, null, more: false);
        }
    }

    /// <summary>Requires the complete public role record, original identifier, reserved classification and page lookahead.</summary>
    private static async Task RequireAsync(ApplicationHttpFixture test, bool direct, string query, string name, string? expectedId, bool more)
    {
        var token = TestContext.Current.CancellationToken;
        using var response = direct ? await test.DirectGetAsync(ApiPath + query) : await test.Browser.GetAsync(BrowserPath + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.ETag);
        using var document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        var row = Assert.Single(document.RootElement.GetProperty(Items).EnumerateArray());
        Assert.Equal(more, document.RootElement.GetProperty(More).GetBoolean());
        Assert.Equal(Fields, row.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(name, row.GetProperty(Name).GetString());
        Assert.Equal(expectedId is null, row.GetProperty(Reserved).GetBoolean());
        Assert.False(string.IsNullOrEmpty(row.GetProperty(Id).GetString()));
        if (expectedId is not null)
        {
            Assert.Equal(expectedId, row.GetProperty(Id).GetString());
        }
    }
}
