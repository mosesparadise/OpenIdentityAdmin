using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Features.ProtocolAdmission;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises the native password lock and its conditional administrator release on each real database.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountUnlockHttpTests(BootstrapFixture fixture)
{
    private const string Suffix = "/unlock", Separator = "/", Event = "UserUnlocked", Confirm = """{"confirmed":true}""";
    private const string Invalid = """{"confirmed":false}""", Wrong = "incorrect-synthetic-password", Locked = "locked", Enabled = "enabled";
    private const string Permission = "users.unlock", Write = "users.write", Read = "users.read", Disable = "users.disable";
    private const int Attempts = 5;

    /// <summary>Locks through real password attempts, checks rollback, races two reviewed unlocks and signs in from a fresh browser.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ANativePasswordLock_When_ReviewedUnlockCommits_Then_FreshSignInSucceedsAndOnlyOneAuditExists(string provider)
    {
        var fault = new AccountEditorAuditFault();
        await using var pilot = await BrowserPilotClient.CreateAsync();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, pilot: pilot, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        var id = await PilotIdAsync(test);
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client, Wrong);
        var partial = await ReviewAsync(test, id, false);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, partial), HttpStatusCode.Conflict);
        for (var attempt = 1; attempt < Attempts; attempt++)
        {
            await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client, Wrong);
        }
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client);
        var tag = await ReviewAsync(test, id, true);
        var stamps = await MembershipTestWire.StampsAsync(test, id);
        await RequireAuthorityAsync(test, id, tag);
        fault.ArmedEvent = Event;
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag), HttpStatusCode.ServiceUnavailable);
        Assert.Equal(1, fault.Fired);
        Assert.Equal(tag, await ReviewAsync(test, id, true));
        Assert.Equal(stamps, await MembershipTestWire.StampsAsync(test, id));
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client);
        fault.ArmedEvent = null;
        await RaceAsync(test, id, tag);
        var fresh = await MembershipTestWire.StampsAsync(test, id);
        Assert.Equal(stamps.Security, fresh.Security);
        Assert.NotEqual(stamps.Concurrency, fresh.Concurrency);
        using var browser = IssuerEnvironment.CreateBrowserClient();
        var flow = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, browser);
        using var accepted = await pilot.Client.ExchangeAsync(flow.Code, flow.Verifier, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        await RequireAuditAsync(test, id);
    }

    /// <summary>Exercises grant withdrawal, exact-version checks and wrong-purpose proof before the write.</summary>
    private static async Task RequireAuthorityAsync(ApplicationHttpFixture test, string id, string tag)
    {
        var actor = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(actor, GrantCases.Identity);
        await GrantState.RemoveClaimAsync(actor, GrantCases.Identity, Permission);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag), HttpStatusCode.Forbidden);
        await GrantState.AddClaimAsync(actor, GrantCases.Identity, GrantCases.ClaimType, Permission);
        foreach (var other in new[] { Read, Write, Disable })
        {
            await GrantState.RemoveClaimAsync(actor, GrantCases.Identity, other);
        }
        Assert.Equal(tag, await ReviewAsync(test, id, true));
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Invalid, tag), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm), HttpStatusCode.PreconditionRequired);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag, await test.TokenAsync()), HttpStatusCode.BadRequest);
    }

    /// <summary>Requires exactly one committed change and rejects a second change on the newly unlocked state.</summary>
    private static async Task RaceAsync(ApplicationHttpFixture test, string id, string tag)
    {
        var proof = await AccountEditorWire.ProofAsync(test, Suffix);
        var replies = await Task.WhenAll(SendAsync(test, id, Confirm, tag), SendAsync(test, id, Confirm, tag, proof));
        using var api = replies[0];
        using var bff = replies[1];
        var success = Assert.Single(replies, item => item.StatusCode == HttpStatusCode.OK);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(replies, item => item != success), HttpStatusCode.PreconditionFailed);
        var current = await ReviewAsync(test, id, false);
        Assert.NotEqual(tag, current);
        Assert.Equal(current, success.Headers.ETag!.ToString());
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, current), HttpStatusCode.Conflict);
    }

    /// <summary>Reads the current native pilot identifier without extracting credentials.</summary>
    private static async Task<string> PilotIdAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        return await db.Set<PilotManifest>().Select(row => row.UserId).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Requires one exact actor/target event and checks the two persisted lockout fields.</summary>
    private static async Task RequireAuditAsync(ApplicationHttpFixture test, string id)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var audit = await db.Set<SecurityAuditIntent>().Where(row => row.Event == Event).SingleAsync(token);
        Assert.Equal((test.Environment.Issuer.Account.ActorId, id), (audit.ActorId, audit.TargetId));
        var user = await db.Users.AsNoTracking().SingleAsync(row => row.Id == id, token);
        Assert.Null(user.LockoutEnd);
        Assert.Equal(0, user.AccessFailedCount);
    }

    /// <summary>Reads the action-specific tag and independently checks the current native lock observation.</summary>
    private static async Task<string> ReviewAsync(ApplicationHttpFixture test, string id, bool locked)
    {
        using var result = await SendAsync(test, id);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        using var json = JsonDocument.Parse(await result.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(locked, json.RootElement.GetProperty(Locked).GetBoolean());
        Assert.True(json.RootElement.GetProperty(Enabled).GetBoolean());
        return result.Headers.ETag!.ToString();
    }

    /// <summary>Uses the real bearer boundary or same-origin cookie session to send one reviewed request.</summary>
    private static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, string id, string? body = null, string? tag = null, string? proof = null) =>
        test.CatalogueAsync(body is null ? HttpMethod.Get : HttpMethod.Post, (proof is null ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) +
            Separator + Uri.EscapeDataString(id) + Suffix, body, tag, direct: proof is null, csrf: proof);
}
