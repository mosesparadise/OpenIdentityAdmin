using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.ApplicationGrants;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Ceremonies;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Exercises consent continuity with real HTTPS, native provider locks and isolated issuer hosts.</summary>
[Collection("administrator-bootstrap")]
public sealed class ManagedConsentContinuityTests(BootstrapFixture fixture)
{
    private const string GovernanceWait = "%AdministratorGovernance%";
    private const int Competitors = 2, Transitions = 2;
    private const long Designated = 2, Disabled = 3;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Require a fresh preview after revocation, then prove exactly one same-version decision and audit survive contention.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ReviewedPolicy_When_RevokedThenConcurrentlyReconfirmed_Then_OnlyOneFreshDecisionCommits(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider);
        var evidence = new ManagedPreapprovalEvidence(test);
        var stale = await evidence.PreviewAsync(ConsentRules.FirstParty, []);
        await evidence.SuspendAsync();
        using var refused = await stale();
        await ApplicationHttpTests.ProblemAsync(refused, HttpStatusCode.PreconditionFailed);
        var first = await evidence.PreviewAsync(ConsentRules.FirstParty, []);
        var external = await evidence.PreviewAsync(ConsentRules.External, [test.Http.Environment.Issuer.Account.ActorId]);
        var responses = await CompeteAsync(test, first, external);
        using var one = responses[0];
        using var two = responses[1];
        var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        var loser = Assert.Single(responses, response => response != winner);
        await ApplicationHttpTests.ProblemAsync(loser, HttpStatusCode.PreconditionFailed);
        await RequireWinnerAsync(test, winner == one ? ConsentRules.FirstParty : ConsentRules.External);
    }

    /// <summary>Observe both HTTPS requests waiting on the same real database session before releasing the governance lock.</summary>
    internal static async Task<HttpResponseMessage[]> CompeteAsync(ManagedCacheTestContext test,
        Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Token);
        await new CeremonyLocks(db).AcquireAsync(new(true, false, [], []), Token);
        var blocker = await DatabaseWaiters.IdentifyAsync(db, Token);
        return await ManagedCacheRaceTests.ReleaseAndJoinAsync(transaction,
            () => DatabaseWaiters.ObserveAsync(test.Http.Environment.Issuer.Account.Journey.Lease, blocker, GovernanceWait, Competitors), first(), second());
    }

    /// <summary>Read the independent registration, policy, approval, subject revocation and durable audit witness after the race.</summary>
    private static async Task RequireWinnerAsync(ManagedCacheTestContext test, string mode)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var policy = await db.Set<ApplicationConsentPolicy>().SingleAsync(row => row.ApplicationId == test.Id, Token);
        var client = await db.Set<ApplicationPolicy>().SingleAsync(row => row.ApplicationId == test.Id, Token);
        Assert.Equal(mode, policy.Mode);
        Assert.Equal(Designated, policy.Revision);
        Assert.Equal(Designated, client.Revision);
        var decision = await policy.ReadAsync(db, Token);
        Assert.NotNull(decision);
        Assert.Equal(client.Revision, decision.RegistrationRevision);
        Assert.Equal(decision.AuditId, (await db.Set<ApplicationConsentAudit>().SingleAsync(Token)).AuditId);
        var subject = test.Http.Environment.Issuer.Account.ActorId;
        if (mode == ConsentRules.External)
        {
            Assert.True(Assert.Single(decision.Accounts).Id == subject);
        }
        else
        {
            Assert.Empty(decision.Accounts);
        }
        Assert.True(await ConsentSuspension.AllowsAsync(db, subject, decision.ApprovedAtRevision, Token));
    }

    /// <summary>Previously approved MFA, an outstanding code and a live access token must all lose authority on withdrawal.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_WarmIssuerPeers_When_ConsentIsWithdrawn_Then_AllOutstandingAuthorityEndsWithinFiveSeconds(string provider)
    {
        var observer = new ConsentCommitObservation();
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System),
            configureApi: services => services.AddDbContext<PlatformDbContext>((_, options) => options.AddInterceptors(observer)));
        var evidence = new ManagedPreapprovalEvidence(test);
        await evidence.DesignateAsync();
        var access = await ManagedRememberedTests.ExchangeAsync(test, await evidence.ApprovedAsync());
        var issued = await evidence.ApprovedAsync();
        var code = await issued.CodeAsync();
        var pending = await evidence.ApprovedAsync();
        var withdraw = await evidence.PreviewAsync(ConsentRules.Explicit, []);
        await observer.WithdrawAsync(test, provider, access, withdraw);
        using var admission = await test.SendAsync(pending.Resume);
        await ManagedTokenEvidence.ErrorAsync(admission, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidToken, local: true);
        using var exchange = await issued.ExchangeAsync(code);
        await ManagedTokenEvidence.ErrorAsync(exchange, HttpStatusCode.BadRequest, OpenIddictConstants.Errors.InvalidGrant);
        var row = Assert.Single((await test.SnapshotAsync()).Interactions, value => value.RequestId == pending.RequestId);
        Assert.Null(row.CodeId);
        Assert.Null(row.AuthorizationId);
    }

    /// <summary>A pre-upgrade decision cannot silently activate. Restoring its witness alone cannot authorize a forced review.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_LegacyApproval_When_Upgraded_Then_OnlyFreshPrivilegedReviewRestoresSignIn(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System));
        var evidence = new ManagedPreapprovalEvidence(test);
        await evidence.DesignateAsync();
        await RestorePredecessorAsync(test);
        var inactive = await evidence.ReadAsync();
        Assert.False(inactive.Current);
        Assert.Equal(ConsentRules.FirstParty, inactive.Mode);
        await RequireBlockedAsync(test);
        await evidence.DesignateAsync();
        var active = await evidence.ReadAsync();
        Assert.True(active.Current);
        Assert.NotEqual(inactive.PolicyVersion, active.PolicyVersion);
        await ManagedRememberedTests.ExchangeAsync(test, await evidence.ApprovedAsync());
    }

    /// <summary>Retain the actual registration and the matching historical digest while removing only the post-upgrade sequence.</summary>
    private static async Task RestorePredecessorAsync(ManagedCacheTestContext test)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Token);
        var policy = await db.Set<ApplicationConsentPolicy>().SingleAsync(row => row.ApplicationId == test.Id, Token);
        var current = await policy.ReadAsync(db, Token);
        Assert.NotNull(current);
        policy.Decision = JsonSerializer.Serialize(new
        {
            current.AuditId,
            current.RegistrationRevision,
            current.CredentialRevision,
            current.Registration,
            current.Accounts
        });
        var digest = policy.Fingerprint();
        Assert.Equal(1, await db.Set<ApplicationConsentAudit>().Where(row => row.AuditId == current.AuditId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Digest, digest), Token));
        await db.SaveChangesAsync(Token);
        await transaction.CommitAsync(Token);
    }

    /// <summary>Clone independently, revoke all grants, re-enable and rotate. Each invalidated approval requires a fresh decision.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_DesignatedClient_When_ClonedRevokedRotatedAndRetired_Then_NoOldApprovalReturns(string provider)
    {
        await using var test = await ManagedCacheTestContext.CreateAsync(fixture, provider, clock: new FactorClock(TimeProvider.System));
        var evidence = new ManagedPreapprovalEvidence(test);
        await evidence.DesignateAsync();
        await RequireExplicitCloneAsync(test);
        var access = await ManagedRememberedTests.ExchangeAsync(test, await evidence.ApprovedAsync());
        await ManagedLifecycleJourneyTests.TransitionAsync(test, false, Designated);
        await GrantIssuerRevocation.ReconcileAsync(test);
        await ManagedLifecycleJourneyTests.TransitionAsync(test, true, Disabled);
        await RequireBlockedAsync(test);
        using var denied = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(denied);
        await evidence.DesignateAsync();
        var renewed = await ManagedRememberedTests.ExchangeAsync(test, await evidence.ApprovedAsync());
        var version = (await ApplicationHttpUpdateEvidence.SnapshotAsync(test.Http, test.Id)).Policy.Revision;
        using var response = await test.Http.UpdateAsync(test.Id, ApplicationHttpUpdateEvidence.Replacement(test.Http.Now),
            ApplicationVersion.Create(test.Id, version), replacement: true);
        var replacement = new ManagedCacheTestContext(test.Http, await ApplicationHttpTests.CreatedAsync(response, HttpStatusCode.OK));
        await ManagedRetirementRaceTests.RequireIssuerDenialAsync(test, renewed);
        await evidence.DesignateAsync();
        var current = new ManagedPreapprovalEvidence(replacement);
        var final = await ManagedRememberedTests.ExchangeAsync(replacement, await current.ApprovedAsync());
        await ManagedRetirementRaceTests.RetireAsync(test, Transitions);
        await ManagedRetirementRaceTests.RequireIssuerDenialAsync(test, final);
    }

    /// <summary>Check the persisted clone decision before any lifecycle mutation against the original.</summary>
    private static async Task RequireExplicitCloneAsync(ManagedCacheTestContext test)
    {
        using var response = await test.Http.CatalogueAsync(HttpMethod.Post, ApplicationCloneHttpTests.Path(test.Id, direct: true),
            ApplicationCloneHttpTests.Input(test.Http.Now), ApplicationVersion.Create(test.Id, Designated));
        var clone = await ApplicationHttpTests.CreatedAsync(response);
        Assert.False(clone.Application.Enabled);
        Assert.NotEqual(test.Id, clone.Application.Id);
        await using var scope = test.Http.Scope();
        await ConsentPolicyEvidence.RequireAsync(scope.ServiceProvider.GetRequiredService<PlatformDbContext>(), clone.Application.Id, Token);
    }

    /// <summary>Neither automatic approval nor forced review can recover missing authority or allocate a request token.</summary>
    private static async Task RequireBlockedAsync(ManagedCacheTestContext test)
    {
        var before = await ManagedJourneyEvidence.DigestAsync(test);
        var initial = ManagedCacheTestContext.Initial();
        using var normal = await test.SendAsync(initial);
        await ManagedCacheTestContext.UnavailableAsync(normal);
        initial[OpenIddictConstants.Parameters.Prompt] = OpenIddictConstants.PromptValues.Consent;
        using var forced = await test.SendAsync(initial);
        await ManagedCacheTestContext.UnavailableAsync(forced);
        Assert.Equal(before, await ManagedJourneyEvidence.DigestAsync(test));
    }
}
