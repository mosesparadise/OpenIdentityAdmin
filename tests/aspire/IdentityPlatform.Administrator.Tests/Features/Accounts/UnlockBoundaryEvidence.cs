using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises disabled accounts, nonzero counters, and natural expiry without changing the native clock.</summary>
internal static class UnlockBoundaryEvidence
{
    private const string Suffix = "/unlock", Separator = "/", Confirm = """{"confirmed":true}""", Event = "UserUnlocked";
    private const string Locked = "locked", Enabled = "enabled", Expires = "expiresAt";
    private const int LifetimeSeconds = 15, Failures = 2;

    /// <summary>Proves confirm cannot change a disabled user or an expired observation, including legacy names.</summary>
    internal static async Task RequireAsync(ApplicationHttpFixture test)
    {
        var actor = test.Environment.Issuer.Account;
        var ids = await UserDirectoryData.SeedAsync(actor);
        var enabled = ids[UserDirectoryData.First];
        var disabled = ids[UserDirectoryData.Second];
        var end = DateTimeOffset.FromUnixTimeSeconds(test.Now.ToUnixTimeSeconds() + LifetimeSeconds);
        await LockAsync(test, enabled, end);
        await LockAsync(test, disabled, end);
        var original = await ReviewAsync(test, enabled, true, true, end);
        var denied = await ReviewAsync(test, disabled, false, true, end);
        await AccountEditorWire.DeniedAsync(PostAsync(test, disabled, denied), HttpStatusCode.Conflict);
        await RequireStateAsync(test, disabled, false, end, Failures);
        actor.Journey.Clock.Now = end.AddSeconds(1);
        await AccountEditorWire.DeniedAsync(PostAsync(test, enabled, original), HttpStatusCode.PreconditionFailed);
        var expired = await ReviewAsync(test, enabled, true, false);
        await AccountEditorWire.DeniedAsync(PostAsync(test, enabled, expired), HttpStatusCode.Conflict);
        await RequireStateAsync(test, enabled, true, end, Failures);
        var next = test.Now.AddSeconds(LifetimeSeconds);
        await LockAsync(test, enabled, next);
        var renewed = await ReviewAsync(test, enabled, true, true, next);
        using var success = await PostAsync(test, enabled, renewed);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        await RequireStateAsync(test, enabled, true, null, 0);
        await AccountEditorEvidence.RequireAuditsAsync(test, enabled, Event);
        await AccountEditorEvidence.RequireAuditsAsync(test, disabled);
    }

    /// <summary>Installs a specified native lock for an existing controlled target with a nonzero failure count.</summary>
    private static async Task LockAsync(ApplicationHttpFixture test, string id, DateTimeOffset end)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var row = await db.Users.SingleAsync(user => user.Id == id, token);
        row.LockoutEnabled = true;
        row.LockoutEnd = end;
        row.AccessFailedCount = Failures;
        row.ConcurrencyStamp = Guid.NewGuid().ToString();
        await db.SaveChangesAsync(token);
    }

    /// <summary>Checks status and limits a locked observation to the actual lock deadline.</summary>
    private static async Task<string> ReviewAsync(ApplicationHttpFixture test, string id, bool enabled, bool locked, DateTimeOffset? end = null)
    {
        using var response = await test.CatalogueAsync(HttpMethod.Get, UserDirectoryData.ApiCollection + Separator + id + Suffix);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(enabled, json.RootElement.GetProperty(Enabled).GetBoolean());
        Assert.Equal(locked, json.RootElement.GetProperty(Locked).GetBoolean());
        if (end.HasValue)
        {
            Assert.Equal(end.Value, json.RootElement.GetProperty(Expires).GetDateTimeOffset());
        }
        return response.Headers.ETag!.ToString();
    }

    /// <summary>Checks exact persisted lockout fields and the original administrative status from a separate context.</summary>
    private static async Task RequireStateAsync(ApplicationHttpFixture test, string id, bool enabled, DateTimeOffset? end, int failures)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = await db.Users.AsNoTracking().SingleAsync(row => row.Id == id, TestContext.Current.CancellationToken);
        Assert.Equal((enabled, end, failures), (user.IsEnabled, user.LockoutEnd, user.AccessFailedCount));
    }

    /// <summary>Submits one conditional unlock using the real bearer path.</summary>
    private static Task<HttpResponseMessage> PostAsync(ApplicationHttpFixture test, string id, string tag) =>
        test.CatalogueAsync(HttpMethod.Post, UserDirectoryData.ApiCollection + Separator + id + Suffix, Confirm, tag);
}
