using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Fails just the first selected withdrawal audit, after native mutation but before commit.</summary>
internal sealed class WithdrawalFault : SaveChangesInterceptor
{
    internal const string Event = "grant-revoked-account-request";
    internal bool Fired
    {
        get; private set;
    }

    /// <summary>Leaves all unrelated saves untouched so an unavailable response alone is insufficient evidence.</summary>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (!Fired && eventData.Context!.ChangeTracker.Entries<SecurityAuditIntent>().Any(row => row.Entity.Event == Event))
        {
            Fired = true;
            throw new DbUpdateException();
        }
        return ValueTask.FromResult(result);
    }
}

/// <summary>Checks withdrawal against the real browser proof, native descendants, two issuer hosts and the durable audit.</summary>
internal static class WithdrawalEvidence
{
    private const string Grants = "/bff/api/v1/authorizations", Tokens = "/bff/api/v1/tokens?pageSize=1";
    private const string Proof = Grants + "/antiforgery/token", Field = "requestToken", Header = "X-CSRF-TOKEN", Origin = "Origin";
    private const string Request = "account-request", Suffix = "/revoke", Revoked = "revoked", Status = "status", Cursor = "nextCursor";
    private static readonly string[] Fields = [Authorization, "subject", "client", "kind", Status, "createdAt", "endsAt"];
    private const string Items = "items", Authorization = "authorizationId", More = "&cursor=";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Shows a failed audit leaves authority live, a successful commit ends it and an explicit repeat is stable.</summary>
    internal static async Task VerifyAsync(ManagedCacheTestContext test, string provider, ConsentCommitObservation observer,
        WithdrawalFault fault, string access)
    {
        var link = Assert.Single((await test.SnapshotAsync()).Interactions, value => value.ConsentAuthorizationId is not null);
        var id = link.ConsentAuthorizationId!;
        observer.Authorization = id;
        await ReadAsync(test, id);
        await ForeignAsync(test);
        using var missing = await SendAsync(test, id, null);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var csrf = (await test.Http.Browser.GetFromJsonAsync<JsonObject>(Proof, Token))![Field]!.GetValue<string>();
        using var rejected = await SendAsync(test, id, csrf, false);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        using var failed = await SendAsync(test, id, csrf);
        Assert.True(fault.Fired);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        await observer.WithdrawAsync(test, provider, access, () => SendAsync(test, id, csrf));
        using var repeated = await SendAsync(test, id, csrf);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var receipt = await repeated.Content.ReadFromJsonAsync<JsonObject>(Token);
        Assert.Equal(Revoked, receipt![Status]!.GetValue<string>());
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var audit = await db.Set<SecurityAuditIntent>().SingleAsync(row => row.Event == WithdrawalFault.Event, Token);
        Assert.Equal(id, audit.TargetId);
        Assert.Equal(test.Http.Environment.Issuer.Account.ActorId, audit.ActorId);
        var statuses = await db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Authorization!.Id == link.AuthorizationId)
            .Select(row => row.Status).ToArrayAsync(Token);
        Assert.NotEmpty(statuses);
        Assert.All(statuses, status => Assert.Equal(Revoked, status));
    }

    /// <summary>Even with genuine issuer proof and the exact native ID, another subject's grant remains invisible and valid.</summary>
    private static async Task ForeignAsync(ManagedCacheTestContext test)
    {
        const string other = "another-account", path = "/account/administrator/security", form = "<form ", end = "</form>";
        const string grant = "Grant", confirm = "Confirm", yes = "yes";
        await using var scope = test.Http.Scope();
        var manager = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var entry = await manager.CreateAsync(new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = test.Id,
            Subject = other,
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent,
            CreationDate = DateTimeOffset.UtcNow
        }, Token);
        var id = (await manager.GetIdAsync(entry, Token))!;
        var client = test.Http.IssuerClient;
        var page = await client.GetStringAsync(path, Token);
        Assert.DoesNotContain(id, page, StringComparison.Ordinal);
        var own = page.Split(form).First(part => part.Contains(grant, StringComparison.Ordinal)).Split(end)[0];
        var fields = new Dictionary<string, string>
        {
            [grant] = id,
            [confirm] = yes,
            [AdministratorJourney.Antiforgery] = AdministratorJourney.Input(own, AdministratorJourney.Antiforgery)
        };
        using var response = await BrowserIssuerHttp.PostAsync(client, path, fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var persisted = await database.Set<OpenIddictEntityFrameworkCoreAuthorization>().AsNoTracking().SingleAsync(row => row.Id == id, Token);
        Assert.Equal(OpenIddictConstants.Statuses.Valid, persisted.Status);
    }

    /// <summary>Checks a real managed row and follows the time continuation without exposing any token identifier.</summary>
    private static async Task ReadAsync(ManagedCacheTestContext test, string id)
    {
        var browser = test.Http.Browser;
        var grants = await browser.GetFromJsonAsync<JsonObject>(Grants, Token);
        Assert.Contains(grants![Items]!.AsArray(), row => row![Authorization]!.GetValue<string>() == id);
        var first = await browser.GetFromJsonAsync<JsonObject>(Tokens, Token);
        var next = first![Cursor]!.GetValue<string>();
        var second = await browser.GetFromJsonAsync<JsonObject>(Tokens + More + next, Token);
        foreach (var page in new[] { first, second })
        {
            var item = Assert.Single(page![Items]!.AsArray())!.AsObject();
            Assert.Null(item[Authorization]);
            Assert.All(item, field => Assert.Contains(field.Key, Fields));
        }
    }

    /// <summary>Sends exactly one browser command with the selected proof and confirmation.</summary>
    private static async Task<HttpResponseMessage> SendAsync(ManagedCacheTestContext test, string id, string? csrf, bool confirmed = true)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Grants + '/' + id + Suffix)
        {
            Content = JsonContent.Create(new { reason = Request, confirmed })
        };
        await request.Content.LoadIntoBufferAsync(Token);
        request.Headers.Add(Origin, test.Http.Browser.BaseAddress!.GetLeftPart(UriPartial.Authority));
        if (csrf is not null)
        {
            request.Headers.Add(Header, csrf);
        }
        return await test.Http.Browser.SendAsync(request, Token);
    }
}
