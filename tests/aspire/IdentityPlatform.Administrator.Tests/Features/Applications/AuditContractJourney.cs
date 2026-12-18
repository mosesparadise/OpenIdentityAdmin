using System.Net;
using System.Text.Json.Nodes;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Checks live audit-only access, provider ordering and redaction through both production HTTP boundaries.</summary>
internal static class AuditContractJourney
{
    internal const string Api = "/api/v1/audit-events", Browser = "/bff" + Api;
    private const string Window = "?from=2024-01-01T00:00:00Z&until=2024-01-02T00:00:00Z";
    private const string Actor = "7bb441fa-d64b-407e-80a9-ff245db63c24", Target = "671898eb-7201-4bf7-b01a-663c29cc7bf8";
    private const string Filter = Window + "&pageSize=1&action=UserCreated&outcome=Accepted&actor=" + Actor + "&target=" + Target;
    private const string Next = "nextCursor", Cursor = "&cursor=", Items = "items", Reference = "correlation", Related = "relatedCorrelation";
    private const string ActorId = "actorId", TargetId = "targetId", Action = "action", Canary = "private-canary";
    private const string User = "User", Created = "UserCreated", Accepted = "Accepted", Hidden = "withheld";
    private const string Outcome = "outcome", Postgres = "PostgreSql";
    private const string Visitor = "Visitor", Registration = "Registration", Lower = "accepted", Digest = "local-session-digest";
    private const string TargetFilter = "&target=", Extra = "0", Expiry = "expiresAt";
    private const byte First = 1, Second = 2, Private = 3, Case = 4, Opaque = 5, End = 6, Before = 7, Inserted = 8;
    private const int WindowRows = 5, ReferenceSize = 64;
    private const long Start = 1704067200, Until = 1704153600;
    private static readonly string[] PageFields = [Expiry, "from", Items, Next, "pageSize", "until"];
    internal static readonly string[] EntryFields = [Action, ActorId, "actorType", Reference, "occurredAt", "outcome", Related, TargetId, "targetType"];
    private static readonly string[] Invalid = ["?pageSize=0", "?pageSize=101", "?pageSize=2&pageSize=1", "?from=2024-01-01T00:00:00Z",
        "?from=2024-01-01T00:00:00Z&until=2024-02-02T00:00:00Z", "?actor=private-canary", "?action=usercreated", "?extra=value", "?cursor=1"];

    /// <summary>Both transports reject current permission loss and session revocation.</summary>
    internal static async Task DeniedAsync(ApplicationHttpFixture test, HttpStatusCode status)
    {
        await SessionAuditJourney.DeniedAsync(test, status);
        using var direct = await test.DirectGetAsync(Api);
        using var browser = await test.Browser.GetAsync(Browser, TestContext.Current.CancellationToken);
        Assert.Equal(status, direct.StatusCode);
        Assert.Equal(status, browser.StatusCode);
    }

    /// <summary>Insert equal timestamps, a private registration selector and boundary decoys, then insert a newer event during paging.</summary>
    internal static async Task VerifyAsync(ApplicationHttpFixture test, string provider)
    {
        await SessionAuditJourney.VerifyAsync(test);
        var token = TestContext.Current.CancellationToken;
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var privateId = await SeedAsync(db, provider);
        var all = await ReadAsync(test, Window);
        var items = all[Items]!.AsArray();
        Assert.Equal(WindowRows, items.Count);
        Assert.Equal(Hidden, items[0]![Action]!.GetValue<string>());
        Assert.Equal(Hidden, items[0]![Outcome]!.GetValue<string>());
        Assert.Null(items[0]![ActorId]);
        Assert.Null(items[0]![TargetId]);
        Assert.Contains(items, item => item![TargetId] is null && item[Action]!.GetValue<string>() == Created);
        Assert.DoesNotContain(Canary, all.ToJsonString());
        Assert.DoesNotContain(privateId.ToString(), all.ToJsonString());
        Assert.Empty((await ReadAsync(test, Window + TargetFilter + Actor))[Items]!.AsArray());

        var first = await ReadAsync(test, Filter);
        var entry = Assert.Single(first[Items]!.AsArray())!;
        Assert.Equal(Actor, entry[ActorId]!.GetValue<string>());
        Assert.Equal(Target, entry[TargetId]!.GetValue<string>());
        Assert.Equal(ReferenceSize, entry[Reference]!.GetValue<string>().Length);
        var cursor = first[Next]!.GetValue<string>();
        db.Add(Row(Inserted, Start + 1));
        await db.SaveChangesAsync(token);
        var last = await ReadAsync(test, Filter + Cursor + cursor);
        Assert.Null(last[Next]);
        var previous = Assert.Single(last[Items]!.AsArray())!;
        Assert.True(JsonNode.DeepEquals(entry[Related], previous[Reference]));
        Assert.False(JsonNode.DeepEquals(entry[Reference], previous[Reference]));
        foreach (var query in Invalid.Append(Filter + Cursor + cursor + Extra).Append(Window + Cursor + cursor))
        {
            using var api = await test.DirectGetAsync(Api + query);
            using var browser = await test.Browser.GetAsync(Browser + query, token);
            Assert.Equal(HttpStatusCode.BadRequest, api.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, browser.StatusCode);
        }
    }

    /// <summary>Seed known positions independently of either HTTP projection.</summary>
    private static async Task<Guid> SeedAsync(PlatformDbContext db, string provider)
    {
        var older = Row(First, Start);
        var newer = Row(Second, Start);
        // PostgreSQL orders by the leading field first. SQL Server compares the trailing bytes first.
        older.Id = new Guid(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, First);
        if (provider == Postgres)
        {
            (older, newer) = (newer, older);
        }
        newer.RelatedCorrelationId = older.CorrelationId;
        var hidden = Row(Private, Start + 1);
        hidden.ActorType = Visitor;
        hidden.TargetType = Registration;
        hidden.Event = hidden.Outcome = Canary;
        var different = Row(Case, Start);
        different.Outcome = Lower;
        var digest = Row(Opaque, Start);
        digest.TargetType = Digest;
        digest.TargetId = Canary;
        db.AddRange(older, newer, hidden, different, digest, Row(End, Until), Row(Before, Start - 1));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return older.CorrelationId;
    }

    /// <summary>Give the fixture rows stable trailing bytes for provider-native comparison.</summary>
    private static SecurityAuditIntent Row(byte key, long instant) => new()
    {
        Id = new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, key),
        Event = Created,
        ActorType = User,
        ActorId = Actor,
        TargetType = User,
        TargetId = Target,
        Outcome = Accepted,
        OccurredAt = instant
    };

    /// <summary>Only the live deadline may differ between the API and the cookie-bound projection.</summary>
    private static async Task<JsonObject> ReadAsync(ApplicationHttpFixture test, string query)
    {
        var token = TestContext.Current.CancellationToken;
        using var api = await test.DirectGetAsync(Api + query);
        using var browser = await test.Browser.GetAsync(Browser + query, token);
        JsonObject? result = null;
        foreach (var response in new[] { api, browser })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var page = JsonNode.Parse(await response.Content.ReadAsStringAsync(token))!.AsObject();
            Assert.Equal(PageFields, page.Select(field => field.Key).Order(StringComparer.Ordinal));
            Assert.All(page[Items]!.AsArray(), item =>
                Assert.Equal(EntryFields, item!.AsObject().Select(field => field.Key).Order(StringComparer.Ordinal)));
            Assert.True(page.Remove(Expiry));
            Assert.True(result is null || JsonNode.DeepEquals(result, page));
            result = page;
        }
        return result!;
    }
}
