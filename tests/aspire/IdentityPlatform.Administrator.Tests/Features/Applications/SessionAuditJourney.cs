using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using IdentityPlatform.Infrastructure.Features.Sessions.Browser;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Exercise the two real BFF journals without granting the API direct access to either store.</summary>
internal static class SessionAuditJourney
{
    internal const string Access = AuditContractJourney.Api + "/session-access";
    private const string Window = "?from=2024-01-01T00:00:00Z&until=2024-01-01T00:00:01Z&pageSize=1";
    private const string Browser = Window + "&journal=browser", Ticket = Window + "&journal=ticket";
    private const string Cursor = "&cursor=", Items = "items", Next = "nextCursor", Correlation = "correlation";
    private const string Related = "relatedCorrelation", Expires = "expiresAt", Action = "action", Occurred = "occurredAt";
    private const string Subject = "private-session-subject", Source = "private-session-source", Actor = "actorId", Target = "targetId";
    private const string Established = "BrowserLoginEstablished", Renewed = "TicketRenewed", Denied = "BrowserLoginDenied";
    private const string Domain = "platform-audit-correlation-v1/", OnlyRenewed = "&action=TicketRenewed", Created = "TicketCreated";
    private const string OnlyDenied = "&action=BrowserLoginDenied&outcome=Committed", Query = "?journal=browser";
    private const long Start = 638396640000000000L;
    private const int DigestLength = 64;
    private static readonly string Digest = new('D', DigestLength);
    private static readonly string[] Invalid = [Browser + "&action=TicketCreated", Ticket + "&action=BrowserLoginEstablished",
        Ticket + "&outcome=Accepted", Browser + "&actor=7bb441fa-d64b-407e-80a9-ff245db63c24",
        Ticket + "&target=7bb441fa-d64b-407e-80a9-ff245db63c24", Browser + "&journal=ticket", "?journal=unknown"];

    /// <summary>The original cookie and bearer cease to work on loss of either permission or session.</summary>
    internal static async Task DeniedAsync(ApplicationHttpFixture test, HttpStatusCode status)
    {
        using var direct = await test.DirectGetAsync(Access);
        Assert.Equal(status, direct.StatusCode);
        foreach (var journal in new[] { Browser, Ticket })
        {
            using var response = await test.Browser.GetAsync(AuditContractJourney.Browser + journal, TestContext.Current.CancellationToken);
            Assert.Equal(status, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    /// <summary>Check API isolation, derived cross-journal references and the one-tick boundary.</summary>
    internal static async Task VerifyAsync(ApplicationHttpFixture test)
    {
        var token = TestContext.Current.CancellationToken;
        using var access = await test.DirectGetAsync(Access);
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        Assert.True(access.Headers.CacheControl?.NoStore);
        Assert.Equal(Expires, Assert.Single(JsonNode.Parse(await access.Content.ReadAsStringAsync(token))!.AsObject()).Key);
        foreach (var path in new[] { Access, AuditContractJourney.Api })
        {
            using var invalid = await test.DirectGetAsync(path + Query);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }
        await using var scope = test.Environment.Client.Services.CreateAsyncScope();
        var privateId = await SeedAsync(scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>());
        var first = await ReadAsync(test, Browser, privateId);
        var ticket = await ReadAsync(test, Ticket, privateId);
        Assert.Equal(Established, first.Row[Action]!.ToString());
        Assert.Equal(Renewed, ticket.Row[Action]!.ToString());
        Assert.True(JsonNode.DeepEquals(ticket.Row[Correlation], first.Row[Related]));
        Assert.Null(ticket.Row[Related]);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Domain + privateId))), ticket.Row[Correlation]!.ToString());
        Assert.NotNull(ticket.Cursor);
        var older = await ReadAsync(test, Ticket + Cursor + ticket.Cursor, privateId);
        Assert.Null(older.Cursor);
        Assert.Equal(Created, older.Row[Action]!.ToString());
        var filtered = await ReadAsync(test, Ticket + OnlyRenewed, privateId);
        Assert.Null(filtered.Cursor);
        Assert.True(JsonNode.DeepEquals(ticket.Row, filtered.Row));
        Assert.NotNull(first.Cursor);
        await RequirePagingAsync(test, first.Cursor, privateId);
    }

    /// <summary>Check ties, last-page termination and cross-journal or mismatched filter rejection.</summary>
    private static async Task RequirePagingAsync(ApplicationHttpFixture test, string cursor, Guid privateId)
    {
        var second = await ReadAsync(test, Browser + Cursor + cursor, privateId);
        Assert.Equal(Denied, second.Row[Action]!.ToString());
        Assert.NotNull(second.Cursor);
        var last = await ReadAsync(test, Browser + Cursor + second.Cursor, privateId);
        Assert.Null(last.Cursor);
        Assert.Equal(second.Row[Occurred]!.ToString(), last.Row[Occurred]!.ToString());
        Assert.NotEqual(second.Row[Correlation]!.ToString(), last.Row[Correlation]!.ToString());
        var filtered = await ReadAsync(test, Browser + OnlyDenied, privateId);
        Assert.True(JsonNode.DeepEquals(filtered.Row, second.Row));
        foreach (var query in Invalid.Append(Ticket + Cursor + cursor).Append(Browser + OnlyDenied + Cursor + cursor))
        {
            using var response = await test.Browser.GetAsync(AuditContractJourney.Browser + query, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    /// <summary>Include authenticated bindings and a ticket digest as leak detectors, plus two time boundary decoys.</summary>
    private static async Task<Guid> SeedAsync(AdminSessionDbContext db)
    {
        var correlation = Guid.NewGuid();
        foreach (var operation in new[] { SessionMutation.Renew, SessionMutation.Create })
        {
            var renew = operation == SessionMutation.Renew;
            db.Add(new AdminSessionAudit
            {
                Id = new Guid(1, 0, 0, 0, 0, 0, 0, 0, 0, 0, renew ? (byte)1 : (byte)0),
                CorrelationId = renew ? correlation : Guid.NewGuid(),
                Digest = Digest,
                Revision = 1,
                OccurredAt = Start,
                Operation = operation,
                Outcome = SessionMutationOutcome.Committed
            });
        }
        foreach (var ticks in new[] { Start - 1, Start, Start, Start + 1, Start + TimeSpan.TicksPerSecond })
        {
            db.Add(new BrowserSessionAudit
            {
                Id = Guid.NewGuid(),
                CorrelationId = Guid.NewGuid(),
                RelatedCorrelationId = correlation,
                Generation = 1,
                OccurredAt = ticks,
                Subject = Subject,
                SourceSession = Source,
                Operation = ticks == Start ? BrowserMutation.Deny : BrowserMutation.Establish
            });
        }
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return correlation;
    }

    /// <summary>Check raw data before accessing the public projection.</summary>
    private static async Task<(JsonNode Row, string? Cursor)> ReadAsync(ApplicationHttpFixture test, string query, Guid privateId)
    {
        var token = TestContext.Current.CancellationToken;
        using var response = await test.Browser.GetAsync(AuditContractJourney.Browser + query, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var text = await response.Content.ReadAsStringAsync(token);
        foreach (var secret in new[] { Subject, Source, Digest, privateId.ToString() })
        {
            Assert.DoesNotContain(secret, text);
        }
        var page = JsonNode.Parse(text)!;
        var row = Assert.Single(page[Items]!.AsArray())!;
        Assert.Equal(AuditContractJourney.EntryFields, row.AsObject().Select(field => field.Key).Order(StringComparer.Ordinal));
        Assert.Null(row[Actor]);
        Assert.Null(row[Target]);
        return (row, page[Next]?.ToString());
    }
}
