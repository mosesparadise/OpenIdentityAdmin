using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.AuthServer.Features.Protocol.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises an explicitly enabled issuer through real management, native forms, PKCE and token storage.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedOfflineTests(BootstrapFixture fixture)
{
    internal const string Request = "openid offline_access";
    private const string Button = "consent-offline";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Require an operator review and distinct human choice before the first encrypted family can be used.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ReviewedWebClient_When_UserApprovesOfflineAccess_Then_OnlyBoundFamilyCanRenew(string provider)
    {
        var fault = new ManagedIssuanceSaveFault();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, services =>
        {
            Enable(services);
            fault.Configure(services);
        });
        await ReviewAsync(test);
        var first = await IssueAsync(test);
        using var wrong = await first.Flow.RefreshAsync(first.Refresh, secret: NativeCacheProfile.Random());
        await ManagedTokenEvidence.ErrorAsync(wrong, HttpStatusCode.Unauthorized, OpenIddictConstants.Errors.InvalidClient);
        var next = await RenewAsync(first);
        using var replay = await first.Flow.RefreshAsync(first.Refresh);
        await ManagedTokenEvidence.ErrorAsync(replay, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
        await RequireRevocationAsync(test, next);
        await UncertainReplayAsync(test, fault);
    }

    /// <summary>A rollback during replay cleanup leaves the independently committed barrier and no false success audit.</summary>
    private static async Task UncertainReplayAsync(ManagedCacheTestContext test, ManagedIssuanceSaveFault fault)
    {
        var first = await IssueAsync(test);
        var next = await RenewAsync(first);
        fault.Event = Replay;
        fault.Witness = () => Task.CompletedTask;
        using var interrupted = await first.Flow.RefreshAsync(first.Refresh);
        await ManagedCacheTestContext.UnavailableAsync(interrupted);
        Assert.True(fault.Fired);
        await RequireRevocationAsync(test, next);
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        const int Blocked = 2;
        var families = await db.Set<OfflineSession>().Where(row => row.Blocked).ToArrayAsync(Token);
        Assert.Equal(Blocked, families.Length);
        const int Minutes = 20;
        Assert.All(families, row => Assert.True(row.ExpiresAt <= DateTimeOffset.FromUnixTimeSeconds(row.AuthenticatedAt).AddMinutes(Minutes).ToUnixTimeSeconds()));
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Replay, Token));
    }

    private const string Replay = "managed-offline-replayed", Renewed = "managed-offline-renewed";
    private const string Full = "openid email orders.read offline_access", Reduced = "email openid offline_access";
    private const string Security = "/account/administrator/security", Handle = "Family";
    private const int BeyondLoginMinutes = 6;
    internal sealed record Credentials(ManagedTokenFlow Flow, string Access, string Refresh);

    /// <summary>Validate scope reduction, current email and expiry independently of the login row and browser cookie.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_OfflineDisclosure_When_ScopeNarrowsAfterLoginExpiry_Then_RemovedAccessCannotReturn(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, Enable);
        await ManagedConsentTest.SeedAsync(test);
        var subject = await ManagedConsentTest.EmailAsync(test, ManagedConsentTest.Address, true);
        await ReviewAsync(test);
        await RequireResourceOnlyAsync(test, await IssueAsync(test, Full), subject);
        var first = await IssueAsync(test, Full);
        var clock = test.Http.Environment.Issuer.Account.Journey.Clock;
        clock.Now = clock.Now.AddMinutes(BeyondLoginMinutes);
        await RemoveInteractionAsync(test);
        await ManagedConsentTest.EmailAsync(test, ManagedConsentTest.ChangedAddress, false);
        var reduced = await RenewAsync(first, Reduced);
        using var profile = await ManagedConsentTest.ReadAsync(test, reduced.Access);
        await ManagedConsentTest.RequireAsync(profile, subject, ManagedConsentTest.ChangedAddress, false);
        using var escalation = await reduced.Flow.RefreshAsync(reduced.Refresh, Full);
        await ManagedTokenEvidence.ErrorAsync(escalation, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
        var omitted = await RenewAsync(reduced, expected: Reduced);
        using var end = await omitted.Flow.RefreshAsync(omitted.Refresh, OpenIddictConstants.Scopes.OpenId);
        Assert.Equal(HttpStatusCode.OK, end.StatusCode);
        using var body = JsonDocument.Parse(await end.Content.ReadAsStringAsync(Token));
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.RefreshToken, out _));
        Assert.Equal(OpenIddictConstants.Scopes.OpenId, body.RootElement.GetProperty(OpenIddictConstants.Parameters.Scope).GetString());
        using var final = await ManagedConsentTest.ReadAsync(test, body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!);
        await ManagedConsentTest.RequireAsync(final, subject, null, false);
    }

    /// <summary>Simulate the absence of the short login and its reference rows independently of the actual retention schedule.</summary>
    private static async Task RemoveInteractionAsync(ManagedCacheTestContext test)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var active = await db.Set<OfflineSession>().SingleAsync(row => row.TokenId != null, Token);
        await db.Set<ManagedScopeReference>().Where(row => row.SelectorDigest == active.SelectorDigest).ExecuteDeleteAsync(Token);
        Assert.Equal(1, await db.Set<ManagedLoginInteraction>().Where(row => row.SelectorDigest == active.SelectorDigest).ExecuteDeleteAsync(Token));
    }

    /// <summary>Removing OpenID also removes the identity token and access to UserInfo.</summary>
    private static async Task RequireResourceOnlyAsync(ManagedCacheTestContext test, Credentials original, string subject)
    {
        var probe = await IntrospectionEvidence.CreateAsync(test);
        await probe.InactiveAsync(original.Refresh);
        await probe.ActiveAsync(original.Access);
        using var allowed = await ManagedConsentTest.ReadAsync(test, original.Access, post: true);
        await ManagedConsentTest.RequireAsync(allowed, subject, ManagedConsentTest.Address, true);
        using var narrowed = await original.Flow.RefreshAsync(original.Refresh, ManagedConsentTest.ApiScope);
        Assert.Equal(HttpStatusCode.OK, narrowed.StatusCode);
        using var body = JsonDocument.Parse(await narrowed.Content.ReadAsStringAsync(Token));
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.IdToken, out _));
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.RefreshToken, out _));
        Assert.Equal(ManagedConsentTest.ApiScope, body.RootElement.GetProperty(OpenIddictConstants.Parameters.Scope).GetString());
        var access = body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!;
        await probe.ActiveAsync(access);
        await probe.InactiveAsync(original.Access);
        using var previous = await ManagedConsentTest.ReadAsync(test, original.Access, post: true);
        await ManagedConsentTest.DeniedAsync(previous);
        using var denied = await ManagedConsentTest.ReadAsync(test, access, post: true, form: true);
        await ManagedConsentTest.DeniedAsync(denied);
    }

    /// <summary>Use the real administrator cookie and antiforgery form. A sign-in-only choice cannot create a family.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_OptionalOfflineAccess_When_DeclinedThenApprovedAndWithdrawn_Then_OnlyTheApprovedFamilyEnds(string provider)
    {
        var failure = new ManagedIssuanceSaveFault();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, services =>
        {
            Enable(services);
            failure.Configure(services);
        });
        await ReviewAsync(test);
        var ordinary = new ManagedTokenFlow(test, Request);
        await ordinary.CacheAsync(OpenIddictConstants.PromptValues.Consent);
        await ordinary.DecideAsync();
        using var once = await ordinary.ExchangeAsync(await ordinary.CodeAsync());
        Assert.Equal(HttpStatusCode.OK, once.StatusCode);
        using var single = JsonDocument.Parse(await once.Content.ReadAsStringAsync(Token));
        Assert.False(single.RootElement.TryGetProperty(OpenIddictConstants.Parameters.RefreshToken, out _));
        Assert.Equal(OpenIddictConstants.Scopes.OpenId, single.RootElement.GetProperty(OpenIddictConstants.Parameters.Scope).GetString());
        var active = await IssueAsync(test);
        failure.Event = RevocationEvidence.FamilyAudit;
        failure.Witness = () => Task.CompletedTask;
        using var failed = await RevocationEvidence.SendAsync(test.Http.IssuerClient, test.ClientIdentifier, active.Refresh, test.Secret);
        await ManagedCacheTestContext.UnavailableAsync(failed);
        Assert.True(failure.Fired);
        active = await RenewAsync(active);
        var page = await test.Http.IssuerClient.GetStringAsync(Security, Token);
        const string form = "<form ", closing = "</form>";
        var offline = Assert.Single(page.Split(form), part => part.Contains(Handle, StringComparison.Ordinal)).Split(closing)[0];
        var fields = new Dictionary<string, string>
        {
            [Handle] = AdministratorJourney.Input(offline, Handle),
            [AdministratorJourney.Antiforgery] = AdministratorJourney.Input(offline, AdministratorJourney.Antiforgery)
        };
        using var withdraw = await BrowserIssuerHttp.PostAsync(test.Http.IssuerClient, Security, fields);
        Assert.Equal(HttpStatusCode.Redirect, withdraw.StatusCode);
        await RequireRevocationAsync(test, active);
        using var original = await ManagedConsentTest.ReadAsync(test, single.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!);
        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        var later = await IssueAsync(test);
        await SubjectEvidence.OfflineAsync(test, single.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!,
            () => RequireRevocationAsync(test, later));
    }

    /// <summary>Ensure a failed late audit cannot undo native consumption or commit any successor.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_RedeemedRefresh_When_TheAuditSaveFails_Then_NoSuccessorSurvivesAndFreshConsentRecovers(string provider)
    {
        var fault = new ManagedIssuanceSaveFault();
        var acknowledgement = new ManagedCacheCompletionFault(false, issuance: true)
        {
            Armed = false
        };
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, services =>
        {
            Enable(services);
            fault.Configure(services);
            acknowledgement.Configure(services);
        }, lifetime: TimeSpan.FromDays(1));
        await ReviewAsync(test);
        var first = await IssueAsync(test);
        var before = await test.SnapshotAsync();
        var entry = Assert.Single(before.Tokens, row => row.Type == OpenIddictConstants.TokenTypeIdentifiers.RefreshToken);
        fault.Event = Renewed;
        fault.Witness = async () =>
        {
            await using var scope = test.Http.Scope();
            var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
            var status = await db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Id == entry.Id).Select(row => row.Status).SingleAsync(Token);
            Assert.Equal(OpenIddictConstants.Statuses.Redeemed, status);
        };
        using var failed = await first.Flow.RefreshAsync(first.Refresh);
        await ManagedCacheTestContext.UnavailableAsync(failed);
        Assert.True(fault.Fired);
        var after = await test.SnapshotAsync();
        Assert.Equal(before.Tokens.Select(row => row.Id), after.Tokens.Select(row => row.Id));
        await RequireRevocationAsync(test, first);
        await LostResponseAsync(test, acknowledgement);
        var recovered = await RenewAsync(await IssueAsync(test));
        await RequireCutoffAsync(test, recovered);
    }

    /// <summary>Observe a committed successor after lost acknowledgement without disclosing it or retrying the renewal.</summary>
    private static async Task LostResponseAsync(ManagedCacheTestContext test, ManagedCacheCompletionFault acknowledgement)
    {
        var original = await IssueAsync(test);
        acknowledgement.Armed = true;
        using var lost = await original.Flow.RefreshAsync(original.Refresh);
        acknowledgement.Armed = false;
        await ManagedCacheTestContext.UnavailableAsync(lost);
        Assert.Equal(1, acknowledgement.Commits);
        Assert.Equal(1, acknowledgement.Faults);
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var family = await db.Set<OfflineSession>().SingleAsync(row => !row.Blocked, Token);
        Assert.True(await db.Set<SecurityAuditIntent>().AnyAsync(row => row.RelatedCorrelationId == family.CorrelationId && row.Event == Renewed, Token));
        Assert.True(await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Id == family.TokenId && row.Status == OpenIddictConstants.Statuses.Valid, Token));
    }

    /// <summary>Use the original persisted deadline even when native validation allows equality or clock skew.</summary>
    private static async Task RequireCutoffAsync(ManagedCacheTestContext test, Credentials recovered)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var family = await db.Set<OfflineSession>().Where(row => !row.Blocked).OrderByDescending(row => row.ExpiresAt).FirstAsync(Token);
        const int Hours = 8;
        var deadline = DateTimeOffset.FromUnixTimeSeconds(family.ExpiresAt);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(family.AuthenticatedAt).AddHours(Hours), deadline);
        test.Http.Environment.Issuer.Account.Journey.Clock.Now = deadline;
        await RequireRevocationAsync(test, recovered);
    }

    /// <summary>Observe two independent issuer connections waiting on the real governance row before concurrent redemption.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_TwoIssuers_When_RefreshIsReplayedConcurrently_Then_OnlyThatFamilyIsRevoked(string provider)
    {
        var observer = new ConsentCommitObservation();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, Enable, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(observer)));
        await ReviewAsync(test);
        var target = await IssueAsync(test);
        var unrelated = await IssueAsync(test);
        var environment = test.Http.Environment;
        using var endpoint = new BrowserHttpsEndpoint();
        await using var peer = await BrowserIssuerHost.CreateHttpsAsync(environment.Issuer.Account.Journey, provider,
            environment.Profile.Registration, environment.Profile.ClientUri, endpoint, configure: Enable, managed: true);
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = endpoint.Address };
        client.DefaultRequestHeaders.Host = environment.Profile.Issuer.Authority;
        var responses = await ManagedConsentContinuityTests.CompeteAsync(test,
            () => target.Flow.RefreshAsync(target.Refresh), () => target.Flow.RefreshAsync(target.Refresh, client: client));
        using var left = responses[0];
        using var right = responses[1];
        Assert.True(responses.Count(response => response.IsSuccessStatusCode) <= 1);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.BadRequest);
        await RequireReplayAsync(test, target);
        await RaceRevocationAsync(test, client);
        var survivor = await RenewAsync(unrelated);
        var withdraw = await new ManagedPreapprovalEvidence(test).PreviewAsync(ConsentRules.Explicit, []);
        await observer.WithdrawAsync(test, provider, survivor.Access, withdraw, Enable);
        await RequireRevocationAsync(test, survivor);
    }

    /// <summary>Prove two issuer processes converge on one atomic family revocation and one client audit.</summary>
    private static async Task RaceRevocationAsync(ManagedCacheTestContext test, HttpClient peer)
    {
        var original = await IssueAsync(test);
        var http = test.Http.IssuerClient;
        using var single = await RevocationEvidence.SendAsync(http, test.ClientIdentifier, original.Access, test.Secret);
        await RevocationEvidence.EmptyAsync(single);
        using var denied = await ManagedConsentTest.ReadAsync(test, original.Access);
        await ManagedConsentTest.DeniedAsync(denied);
        var next = await RenewAsync(original);
        using var stale = await RevocationEvidence.SendAsync(http, test.ClientIdentifier, original.Refresh, test.Secret);
        await RevocationEvidence.EmptyAsync(stale);
        using var active = await ManagedConsentTest.ReadAsync(test, next.Access);
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        var results = await ManagedConsentContinuityTests.CompeteAsync(test,
            () => RevocationEvidence.SendAsync(http, test.ClientIdentifier, next.Refresh, test.Secret),
            () => RevocationEvidence.SendAsync(peer, test.ClientIdentifier, next.Refresh, test.Secret));
        using var left = results[0];
        using var right = results[1];
        await RevocationEvidence.EmptyAsync(left);
        await RevocationEvidence.EmptyAsync(right);
        await RevocationEvidence.AuditAsync(test, family: true);
        await RequireRevocationAsync(test, next);
    }

    /// <summary>Re-read the entire native family, including any concurrently committed successor.</summary>
    internal static async Task RequireReplayAsync(ManagedCacheTestContext test, Credentials target)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var family = await db.Set<OfflineSession>().SingleAsync(row => row.Blocked, Token);
        Assert.Equal(1, await db.Set<SecurityAuditIntent>().CountAsync(row => row.Event == Replay, Token));
        Assert.Equal(OpenIddictConstants.Statuses.Revoked, await ManagedTokenEvidence.AuthorizationStatusAsync(test, family.AuthorizationId!));
        var linked = (await test.SnapshotAsync()).Tokens.Where(row => row.Authorization?.Id == family.AuthorizationId).ToArray();
        const int MaximumLinkedRefreshTokens = 2;
        Assert.InRange(linked.Count(row => row.Type == OpenIddictConstants.TokenTypeIdentifiers.RefreshToken), 1, MaximumLinkedRefreshTokens);
        Assert.All(linked, row => Assert.Equal(OpenIddictConstants.Statuses.Revoked, row.Status));
        using var denied = await ManagedConsentTest.ReadAsync(test, target.Access);
        await ManagedConsentTest.DeniedAsync(denied);
    }

    /// <summary>Confirm the application setting independently through real administrative HTTPS.</summary>
    internal static async Task ReviewAsync(ManagedCacheTestContext test)
    {
        var review = await new ManagedPreapprovalEvidence(test).PreviewAsync(ConsentRules.Offline, []);
        using var approved = await review();
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
    }

    /// <summary>Bind initial credentials to an explicit prompt and a separate affirmative offline decision.</summary>
    internal static async Task<Credentials> IssueAsync(ManagedCacheTestContext test, string request = Request)
    {
        var flow = new ManagedTokenFlow(test, request);
        await flow.CacheAsync(OpenIddictConstants.PromptValues.Consent);
        var consent = await flow.ConsentAsync(page => Assert.True(page.Contains(Button, StringComparison.Ordinal)));
        using var decision = await ManagedHumanHttp.DecideAsync(test, consent, offline: true);
        await ManagedTokenFlow.ResumeRedirectAsync(test, decision, flow.Resume);
        using var exchange = await flow.ExchangeAsync(await flow.CodeAsync());
        return await ReadAsync(flow, exchange, request);
    }

    /// <summary>Require an actual rotation and the exact effective scope, withholding all credentials from diagnostics.</summary>
    internal static async Task<Credentials> RenewAsync(Credentials previous, string? requested = null, string? expected = null)
    {
        using var response = await previous.Flow.RefreshAsync(previous.Refresh, requested);
        var next = await ReadAsync(previous.Flow, response, expected ?? requested ?? Request);
        Assert.True(previous.Refresh != next.Refresh);
        return next;
    }

    /// <summary>Use boolean comparisons for opaque credentials and independent scope membership checks.</summary>
    internal static async Task<Credentials> ReadAsync(ManagedTokenFlow flow, HttpResponseMessage response, string expected)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token));
        var refresh = body.RootElement.GetProperty(OpenIddictConstants.Parameters.RefreshToken).GetString()!;
        var access = body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!;
        Assert.True(access.Length > 0 && refresh.Length > 0);
        Assert.True(expected.Split(' ').ToHashSet(StringComparer.Ordinal)
            .SetEquals(body.RootElement.GetProperty(OpenIddictConstants.Parameters.Scope).GetString()!.Split(' ')));
        return new(flow, access, refresh);
    }

    /// <summary>Deny the credential and the associated signed bearer at the platform's live authority boundary.</summary>
    internal static async Task RequireRevocationAsync(ManagedCacheTestContext test, Credentials credentials)
    {
        using var revoked = await credentials.Flow.RefreshAsync(credentials.Refresh);
        await ManagedTokenEvidence.ErrorAsync(revoked, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
        using var profile = await ManagedConsentTest.ReadAsync(test, credentials.Access);
        await ManagedConsentTest.DeniedAsync(profile);
    }

    /// <summary>Exercise the candidate profile in isolated issuer fixtures while the default remains code only.</summary>
    internal static void Enable(IServiceCollection services) =>
        ManagedRefreshProfile.Register(services, true, bool.TrueString, Environments.Development);
}
