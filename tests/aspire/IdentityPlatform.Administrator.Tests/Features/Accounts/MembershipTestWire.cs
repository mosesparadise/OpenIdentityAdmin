using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Supplies shared HTTP and native evidence for assignment and removal using independent test expectations.</summary>
internal static class MembershipTestWire
{
    private const string Removal = "/removals";
    internal const string First = "report-id", Second = "ledger-id", Legacy = "Legacy role ", Other = "Ledger";
    internal const string Assigned = "UserRoleAssigned", Related = "AssignedToUser", User = "User", Role = "Role";
    internal const string Id = "id", Roles = "roles", UserId = "userId", Name = "name", Expiry = "expiresAt", Suffix = "/roles", Separator = "/";
    private static readonly string[] Fields = [Expiry, Roles, UserId];

    /// <summary>Reads committed stamps from a fresh context without emitting their private values.</summary>
    internal static async Task<(string? Security, string? Concurrency)> StampsAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var row = await database.Users.AsNoTracking().Where(user => user.Id == id)
            .Select(user => new { user.SecurityStamp, user.ConcurrencyStamp }).SingleAsync(TestContext.Current.CancellationToken);
        return (StampHash(row.SecurityStamp), StampHash(row.ConcurrencyStamp));
    }

    /// <summary>Returns a one-way fingerprint for assertions so failed test output cannot contain native stamps.</summary>
    private static string? StampHash(string? stamp) => stamp is null ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stamp)));

    /// <summary>Seeds independently addressable custom role identifiers and creates the target with the genuine API.</summary>
    internal static async Task<(string Id, string Tag)> SeedAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.Roles.AddRange(new IdentityRole(Legacy) { Id = First, NormalizedName = Legacy.ToUpperInvariant() },
            new IdentityRole(Other) { Id = Second, NormalizedName = Other.ToUpperInvariant() });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        using var create = await AccountEditorWire.SendAsync(test, HttpMethod.Post, true, name: AccountEditorWire.Name);
        return await AccountEditorWire.ProfileAsync(test, create, HttpStatusCode.Created, AccountEditorWire.Name, null);
    }

    /// <summary>Sends a read or a single conditional assignment through the fixed bearer or cookie route.</summary>
    internal static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, string id, string? role = null, string? tag = null, string? proof = null, bool remove = false, bool browser = false) =>
        test.CatalogueAsync(role is null ? HttpMethod.Get : HttpMethod.Post,
            (proof is null && !browser ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) + Separator + Uri.EscapeDataString(id) + Suffix + (remove ? Removal : string.Empty),
            role is null ? null : JsonSerializer.Serialize(new
            {
                roleId = role
            }), tag, direct: proof is null && !browser, csrf: proof);

    /// <summary>Reads the user's independently sorted complete native set, exact public schema and strong validator.</summary>
    internal static async Task<string> ReadAsync(ApplicationHttpFixture test, string id, params string[] expected)
    {
        using var response = await SendAsync(test, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var root = json.RootElement;
        Assert.Equal(Fields, root.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, root.GetProperty(UserId).GetString());
        Assert.InRange(root.GetProperty(Expiry).GetDateTimeOffset(), test.Now.AddTicks(1), test.SignedAccessExpiry);
        var roles = root.GetProperty(Roles).EnumerateArray().ToArray();
        Assert.Equal(expected.Order(StringComparer.Ordinal), roles.Select(role => role.GetProperty(Id).GetString()));
        Assert.All(roles, role => Assert.Equal([Id, Name], role.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal)));
        return response.Headers.ETag!.ToString();
    }

}
