using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Administrator.Tests.Features.ProtocolAdmission;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Exercises the real management boundary and the pilot issuer before and after committing disablement.</summary>
[Collection("administrator-bootstrap")]
public sealed class AccountDisablementHttpTests(BootstrapFixture fixture)
{
    private const string Suffix = "/disable", Separator = "/", Confirm = """{"reason":"security","confirmed":true}""";
    private const string Refused = """{"reason":"security","confirmed":false}""", UnknownReason = """{"reason":"other","confirmed":true}""";
    private const string Audit = "UserDisabledForSecurity", Name = "userName", Enabled = "enabled", Id = "id", Expiry = "expiresAt";
    private const string Read = "users.read", Write = "users.write", Disable = "users.disable", Proof = "requestToken";
    private const string TokenPath = UserDirectoryData.BrowserCollection + "/disable/antiforgery/token";
    private static readonly string[] Fields = [Enabled, Expiry, Id, Name];

    /// <summary>Verifies rollback against live credentials and races two authorized submissions against one reviewed version.</summary>
    [Theory]
    [InlineData("PostgreSql", Traits = ["Provider", "PostgreSql"])]
    [InlineData("SqlServer", Traits = ["Provider", "SqlServer"])]
    public async Task Given_ALivePilotSession_When_DisablementFailsThenCommits_Then_OnlyTheCommittedChangeInvalidatesCredentials(string provider)
    {
        var token = TestContext.Current.CancellationToken;
        var fault = new AccountEditorAuditFault();
        await using var pilot = await BrowserPilotClient.CreateAsync();
        await using var test = await ApplicationHttpFixture.CreateAsync(fixture, provider, pilot: pilot, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(fault)));
        using var browser = IssuerEnvironment.CreateBrowserClient();
        var flow = await PilotReplayJourney.AuthorizeAsync(test.Environment, pilot.Client, browser);
        var (id, _) = await pilot.Client.ExpectedIdentity(flow, token);
        var tag = await ReadAsync(test, id, true);
        var before = await MembershipTestWire.StampsAsync(test, id);
        var evidence = await DisablementEvidence.SeedAsync(test, id);
        await RequireRollbackAsync(test, fault, evidence, id, tag, flow.ExpectedSessionId!);
        Assert.Equal(before, await MembershipTestWire.StampsAsync(test, id));
        var usable = pilot.Client.Prepare(prompt: OpenIddictConstants.PromptValues.None);
        using var positive = await browser.GetAsync(pilot.Client.StartUri(usable), token);
        Assert.Equal(1, usable.CallbackCount);
        Assert.False(string.IsNullOrEmpty(usable.Code));
        fault.ArmedEvent = null;
        await RaceAsync(test, id, tag);
        var after = await MembershipTestWire.StampsAsync(test, id);
        Assert.NotEqual(before.Security, after.Security);
        Assert.NotEqual(before.Concurrency, after.Concurrency);
        await evidence.RequireAsync(test, id, flow.ExpectedSessionId!, revoked: true);
        using var denied = await pilot.Client.ExchangeAsync(flow.Code, flow.Verifier, cancellationToken: token);
        Assert.Equal(HttpStatusCode.BadRequest, denied.StatusCode);
        var silent = pilot.Client.Prepare(prompt: OpenIddictConstants.PromptValues.None);
        using var result = await browser.GetAsync(pilot.Client.StartUri(silent), token);
        Assert.Equal(OpenIddictConstants.Errors.LoginRequired, silent.Error);
        Assert.True(string.IsNullOrEmpty(silent.Code));
        await PilotReplayJourney.RequireDeniedPasswordAsync(test.Environment, pilot.Client);
    }

    /// <summary>Fail at audit insertion and independently remove the pending suspension during a successful audit save.</summary>
    private static async Task RequireRollbackAsync(ApplicationHttpFixture test, AccountEditorAuditFault fault,
        DisablementEvidence evidence, string id, string tag, string session)
    {
        fault.ArmedEvent = Audit;
        foreach (var drift in new[] { false, true })
        {
            fault.DropSuspension = drift;
            var previous = fault.Fired;
            await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag), HttpStatusCode.ServiceUnavailable);
            Assert.Equal(previous + 1, fault.Fired);
            Assert.Equal(tag, await ReadAsync(test, id, true));
            await evidence.RequireAsync(test, id, session, revoked: false);
        }
    }

    /// <summary>Exercises separate grants and preconditions, including a successful write by an actor without directory or profile authority.</summary>
    private static async Task RaceAsync(ApplicationHttpFixture test, string id, string tag)
    {
        var account = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, Disable);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id), HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag), HttpStatusCode.Forbidden);
        await GrantState.AddClaimAsync(account, GrantCases.Identity, GrantCases.ClaimType, Disable);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, Write);
        await GrantState.RemoveClaimAsync(account, GrantCases.Identity, Read);
        Assert.Equal(tag, await ReadAsync(test, id, true));
        await AccountEditorWire.DeniedAsync(SendAsync(test, account.ActorId), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Refused, tag), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, UnknownReason, tag), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm), HttpStatusCode.PreconditionRequired);
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, tag, await test.TokenAsync()), HttpStatusCode.BadRequest);
        using var proof = await test.Browser.GetAsync(TokenPath, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, proof.StatusCode);
        using var json = JsonDocument.Parse(await proof.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var pair = await Task.WhenAll(SendAsync(test, id, Confirm, tag), SendAsync(test, id, Confirm, tag, json.RootElement.GetProperty(Proof).GetString()));
        using var bearer = pair[0];
        using var browser = pair[1];
        var success = Assert.Single(pair, row => row.StatusCode == HttpStatusCode.OK);
        await UserDirectoryHttpTests.RequireProblemAsync(Assert.Single(pair, row => row != success), HttpStatusCode.PreconditionFailed);
        var current = await ReadAsync(test, id, false);
        Assert.NotEqual(tag, current);
        Assert.Equal(current, success.Headers.ETag!.ToString());
        await AccountEditorWire.DeniedAsync(SendAsync(test, id, Confirm, current), HttpStatusCode.Conflict);
    }

    /// <summary>Obtains the separate action tag and checks a closed status-only response.</summary>
    private static async Task<string> ReadAsync(ApplicationHttpFixture test, string id, bool enabled)
    {
        using var response = await SendAsync(test, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(Fields, json.RootElement.EnumerateObject().Select(row => row.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, json.RootElement.GetProperty(Id).GetString());
        Assert.Equal(enabled, json.RootElement.GetProperty(Enabled).GetBoolean());
        return response.Headers.ETag!.ToString();
    }

    /// <summary>Submits one real bearer or cookie-backed request using the original conditional header.</summary>
    private static Task<HttpResponseMessage> SendAsync(ApplicationHttpFixture test, string id, string? body = null, string? tag = null, string? proof = null) =>
        test.CatalogueAsync(body is null ? HttpMethod.Get : HttpMethod.Post, (proof is null ? UserDirectoryData.ApiCollection : UserDirectoryData.BrowserCollection) +
            Separator + Uri.EscapeDataString(id) + Suffix, body, tag, direct: proof is null, csrf: proof);
}
