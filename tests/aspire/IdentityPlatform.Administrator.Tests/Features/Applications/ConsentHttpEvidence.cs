using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Applications;

/// <summary>Exercises both real protected transports with independent decision, session, audit and native revocation observations.</summary>
internal sealed class ConsentHttpEvidence(ApplicationHttpFixture test, string id, bool direct, string? proof, ApplicationWriteFault fault)
{
    private const string First = "first-party", Explicit = "explicit", External = "external", Reason = "configuration", Other = "security";
    private const string Api = "/api/v1/applications/", Browser = "/bff/api/v1/applications/", Policy = "/access-policy";
    private const string Permission = "applications.preapprove", OfflinePermission = "applications.offline";
    private const string Offline = "offline";
    private const int Decisions = 5, GrantMinutes = 10;
    private string Path => (direct ? Api : Browser) + Uri.EscapeDataString(id) + Policy;
    private string Subject => test.Environment.Issuer.Account.ActorId;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>The sign-in-only restriction applies before preview, even with the right permissions and valid versions.</summary>
    internal async Task RequireIneligibleAsync(string version)
    {
        var current = await ReadAsync(version);
        using var denied = await SendAsync(HttpMethod.Post, new(First, [], current.PolicyVersion, Reason, true, false, string.Empty), version);
        await ApplicationHttpTests.ProblemAsync(denied, HttpStatusCode.Conflict);
    }

    /// <summary>Confirm both exceptions and withdraw. All three decisions supersede the prior policy and revoke prior access.</summary>
    internal async Task RequireChangesAsync(string version)
    {
        var deadline = await ApplicationHttpUpdateEvidence.NativeDeadlineAsync(test);
        await SeedAsync();
        var first = await ChangeAsync(version, First, []);
        using var blocked = await test.CatalogueAsync(HttpMethod.Put, ApplicationScopeHttpTests.Path(id, direct),
            ApplicationScopeHttpTests.Assign, first, direct: direct, csrf: proof);
        await ApplicationHttpTests.ProblemAsync(blocked, HttpStatusCode.Conflict);
        var external = await ChangeAsync(first, External, [Subject]);
        var withdrawn = await ChangeAsync(external, Explicit, []);
        Assert.Equal(Explicit, (await ReadAsync(withdrawn)).Mode);
        var reviewed = await ChangeAsync(withdrawn, Offline, []);
        Assert.True((await ReadAsync(reviewed)).Current);
        await RequireSwitchAsync(true);
        await LegacyAsync(reviewed);
        await ChangeAsync(reviewed, Explicit, []);
        await RequireSwitchAsync(false);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var policy = await db.Set<ApplicationConsentPolicy>().SingleAsync(row => row.ApplicationId == id, Token);
        Assert.Equal(Explicit, policy.Mode);
        Assert.Equal(Decisions + 1, policy.Revision);
        Assert.Equal(Decisions, await db.Set<ApplicationConsentAudit>().CountAsync(row => row.Reason == ApplicationLifecycleReason.Configuration, Token));
        Assert.Equal(OpenIddictConstants.Statuses.Revoked, await db.Set<OpenIddictEntityFrameworkCoreAuthorization>()
            .Where(row => row.Application!.Id == id).Select(row => row.Status).SingleAsync(Token));
        Assert.Equal(OpenIddictConstants.Statuses.Revoked, await db.Set<OpenIddictEntityFrameworkCoreToken>()
            .Where(row => row.Application!.Id == id).Select(row => row.Status).SingleAsync(Token));
        if (direct)
        {
            var grant = await db.RoleClaims.AsNoTracking().SingleAsync(row => row.ClaimValue == OfflinePermission, Token);
            Assert.Equal(1, await db.RoleClaims.Where(row => row.Id == grant.Id).ExecuteDeleteAsync(Token));
            using var missing = await test.CatalogueAsync(HttpMethod.Get, Path, direct: true);
            await ApplicationHttpTests.ProblemAsync(missing, HttpStatusCode.Forbidden);
            grant.Id = default;
            db.Add(grant);
            await db.SaveChangesAsync(Token);
            Assert.True(await db.RoleClaims.Where(row => row.ClaimValue == Permission).ExecuteDeleteAsync(Token) > 0);
        }
        else
        {
            test.Environment.Issuer.Account.Journey.Clock.Now = deadline;
        }
        using var denied = await test.CatalogueAsync(HttpMethod.Get, Path, direct: direct);
        await ApplicationHttpTests.ProblemAsync(denied, direct ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized);
    }

    /// <summary>The original v1 operation still reports explicit sign-in and cannot overwrite offline approval.</summary>
    private async Task LegacyAsync(string version)
    {
        const string legacy = "/consent-policy";
        var route = (direct ? Api : Browser) + Uri.EscapeDataString(id) + legacy;
        using var read = await test.CatalogueAsync(HttpMethod.Get, route, direct: direct);
        var current = await RequireAsync(read, version);
        Assert.Equal(Explicit, current.Mode);
        var proposal = new ConsentChange(First, [], current.PolicyVersion, Reason, true, false, string.Empty);
        using var denied = await test.CatalogueAsync(HttpMethod.Post, route, JsonSerializer.Serialize(proposal, JsonSerializerOptions.Web),
            version, direct: direct, csrf: proof);
        await ApplicationHttpTests.ProblemAsync(denied, HttpStatusCode.Conflict);
    }

    /// <summary>Verify native permission and the separate decision without relying on a successful API projection.</summary>
    private async Task RequireSwitchAsync(bool active)
    {
        await using var scope = test.Scope();
        var database = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var row = await database.Set<ApplicationOfflinePolicy>().SingleAsync(value => value.ApplicationId == id, Token);
        Assert.Equal(active ? ApplicationOfflinePolicy.Enabled : ApplicationOfflinePolicy.Disabled, row.Mode);
        var client = await database.Set<OpenIddictEntityFrameworkCoreApplication>().SingleAsync(value => value.Id == id, Token);
        Assert.Equal(active, JsonSerializer.Deserialize<string[]>(client.Permissions!)!.Contains(OpenIddictConstants.Permissions.GrantTypes.RefreshToken));
    }

    /// <summary>Preview cannot write. A substituted reason or a replay must never publish a decision.</summary>
    private async Task<string> ChangeAsync(string version, string mode, string[] subjects)
    {
        var prior = await ReadAsync(version);
        var input = new ConsentChange(mode, subjects, prior.PolicyVersion, Reason, mode == First, false, string.Empty);
        if (!direct)
        {
            using var missing = await test.CatalogueAsync(HttpMethod.Post, Path, JsonSerializer.Serialize(input, JsonSerializerOptions.Web), version, direct: false);
            await ApplicationHttpTests.ProblemAsync(missing, HttpStatusCode.BadRequest);
        }
        using var preview = await SendAsync(HttpMethod.Post, input, version);
        var review = await RequireAsync(preview, version);
        Assert.Equal(mode, review.ProposedMode);
        Assert.Equal(subjects, review.ResolvedSubjects);
        Assert.Equal(prior.PolicyVersion, (await ReadAsync(version)).PolicyVersion);
        var approved = input with
        {
            Confirmed = true,
            Review = review.Review
        };
        using var changed = await SendAsync(HttpMethod.Put, approved with
        {
            Reason = Other
        }, version);
        await ApplicationHttpTests.ProblemAsync(changed, HttpStatusCode.PreconditionFailed);
        if (mode == First)
        {
            await RequireRollbackAsync(approved, version);
        }
        using var saved = await SendAsync(HttpMethod.Put, approved, version);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var next = saved.Headers.ETag!.ToString();
        Assert.NotEqual(version, next);
        var result = await RequireAsync(saved, next);
        Assert.Equal(mode, result.Mode);
        Assert.Equal(subjects, result.Subjects);
        Assert.NotEqual(prior.PolicyVersion, result.PolicyVersion);
        using var replay = await SendAsync(HttpMethod.Put, approved, version);
        await ApplicationHttpTests.ProblemAsync(replay, HttpStatusCode.PreconditionFailed);
        return next;
    }

    /// <summary>Failure at the final audit save must roll back both native revocations and both policy versions.</summary>
    private async Task RequireRollbackAsync(ConsentChange approved, string version)
    {
        fault.Armed = true;
        using var failed = await SendAsync(HttpMethod.Put, approved, version);
        await ApplicationHttpTests.ProblemAsync(failed, HttpStatusCode.ServiceUnavailable);
        Assert.True(fault.Fired);
        Assert.Equal(approved.PolicyVersion, (await ReadAsync(version)).PolicyVersion);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.False(await db.Set<ApplicationConsentAudit>().AnyAsync(Token));
        Assert.Equal(OpenIddictConstants.Statuses.Valid, await db.Set<OpenIddictEntityFrameworkCoreAuthorization>()
            .Where(row => row.Application!.Id == id).Select(row => row.Status).SingleAsync(Token));
        Assert.Equal(OpenIddictConstants.Statuses.Valid, await db.Set<OpenIddictEntityFrameworkCoreToken>()
            .Where(row => row.Application!.Id == id).Select(row => row.Status).SingleAsync(Token));
    }

    /// <summary>Capture the original policy version for a new choice.</summary>
    private async Task<ConsentReview> ReadAsync(string version)
    {
        using var read = await test.CatalogueAsync(HttpMethod.Get, Path, direct: direct);
        return await RequireAsync(read, version);
    }

    /// <summary>Require an exact non-cacheable registration and authority lifetime.</summary>
    private async Task<ConsentReview> RequireAsync(HttpResponseMessage response, string version)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(version, response.Headers.ETag!.ToString());
        Assert.True(response.Headers.CacheControl!.NoStore);
        var result = (await response.Content.ReadFromJsonAsync<ConsentReview>(Token))!;
        Assert.Equal(id, result.Application.Id);
        Assert.True(result.Current);
        Assert.True(result.ExpiresAt > test.Now);
        return result;
    }

    /// <summary>Send a single request with the original strong precondition and browser proof.</summary>
    private Task<HttpResponseMessage> SendAsync(HttpMethod method, ConsentChange input, string version) =>
        test.CatalogueAsync(method, Path, JsonSerializer.Serialize(input, JsonSerializerOptions.Web), version, direct: direct, csrf: proof);

    /// <summary>Populate a valid native family before designation.</summary>
    private async Task SeedAsync()
    {
        await using var scope = test.Scope();
        var authorizations = scope.ServiceProvider.GetRequiredService<IOpenIddictAuthorizationManager>();
        var authorization = await authorizations.CreateAsync(new OpenIddictAuthorizationDescriptor
        {
            ApplicationId = id,
            Subject = Subject,
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.AuthorizationTypes.Permanent
        }, Token);
        await scope.ServiceProvider.GetRequiredService<IOpenIddictTokenManager>().CreateAsync(new OpenIddictTokenDescriptor
        {
            ApplicationId = id,
            AuthorizationId = await authorizations.GetIdAsync(authorization, Token),
            Subject = Subject,
            Status = OpenIddictConstants.Statuses.Valid,
            Type = OpenIddictConstants.TokenTypeIdentifiers.AccessToken,
            CreationDate = test.Now.UtcDateTime,
            ExpirationDate = test.Now.AddMinutes(GrantMinutes).UtcDateTime
        }, Token);
    }
}
