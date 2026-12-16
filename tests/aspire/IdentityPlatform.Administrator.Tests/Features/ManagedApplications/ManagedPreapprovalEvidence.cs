using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Administrator.Tests.Fixtures.Governance;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Crosses both real HTTPS hosts and checks independent account, grant and policy state on both stores.</summary>
internal sealed class ManagedPreapprovalEvidence(ManagedCacheTestContext test)
{
    private const string First = "first-party", External = "external", Explicit = "explicit", Force = "consent";
    private const string Endpoint = "/api/v1/applications/", Suffix = "/consent-policy", Reason = "configuration";
    private const string Continue = "id=\"continue-link\"", Remember = "consent-remember", Once = "Allow sign-in once";
    private const string Approved = "Your organization approved", FirstAudit = "managed-first-party-sign-in", ExternalAudit = "managed-external-sign-in";
    private const string Refused = "managed-preapproval-denied";
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private string Subject => test.Http.Environment.Issuer.Account.ActorId;

    /// <summary>Ordinary remembrance cannot confer or substitute for first-party access. A later subject revocation overrides it.</summary>
    internal async Task FirstPartyAsync()
    {
        await DesignateAsync();
        var access = await AutomaticAsync(FirstAudit);
        var forced = await BeginAsync(Force);
        await forced.DecideAsync(false, html =>
        {
            Assert.True(html.Contains(Once, StringComparison.Ordinal));
            Assert.False(html.Contains(Remember, StringComparison.Ordinal));
        });
        await SuspendAsync();
        using var denied = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(denied);
        await UnmatchedAsync(null);
        await DesignateAsync();
        var restored = await ApprovedAsync(FirstAudit);
        var code = await restored.CodeAsync();
        await SuspendAsync();
        using var stale = await restored.ExchangeAsync(code);
        await ManagedTokenEvidence.ErrorAsync(stale, HttpStatusCode.BadRequest, OpenIddict.Abstractions.OpenIddictConstants.Errors.InvalidGrant);
        await ChangeAsync(Explicit, []);
        var ordinary = await BeginAsync(null);
        await ordinary.DecideAsync(false, html => Assert.True(html.Contains(Remember, StringComparison.Ordinal)));
    }

    /// <summary>After removing additional permissions, require the exact enrolled ID even on forced review.</summary>
    internal async Task ExternalAsync()
    {
        await ClearScopesAsync();
        var other = await GovernanceAccounts.AddAsync(test.Http.Environment.Issuer.Account, platformMember: false);
        await ChangeAsync(External, [other]);
        await UnmatchedAsync(Force);
        await ChangeAsync(External, [Subject]);
        var access = await AutomaticAsync(ExternalAudit);
        var forced = await BeginAsync(Force);
        await forced.DecideAsync(true, html => Assert.False(html.Contains(Remember, StringComparison.Ordinal)));
        await ManagedRememberedTests.ExchangeAsync(test, forced);
        await ChangeAsync(Explicit, []);
        using var denied = await ManagedConsentTest.ReadAsync(test, access);
        await ManagedConsentTest.DeniedAsync(denied);
    }

    /// <summary>A keyed confidential web application uses its current callback and fresh signed assertion for sign-in only.</summary>
    internal async Task KeyedAsync(Func<string> sign)
    {
        await ClearScopesAsync();
        await DesignateAsync();
        var flow = await ApprovedAsync(FirstAudit);
        await ManagedRememberedTests.ExchangeAsync(test, flow, sign());
    }

    /// <summary>Remove all additional assignments through the protected management endpoint before designation.</summary>
    private async Task ClearScopesAsync()
    {
        var path = ApplicationScopeHttpTests.Path(test.Id, direct: true);
        using var read = await test.Http.CatalogueAsync(HttpMethod.Get, path);
        using var clear = await test.Http.CatalogueAsync(HttpMethod.Put, path, ApplicationScopeHttpTests.Clear, read.Headers.ETag!.ToString());
        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
    }

    /// <summary>Designate an eligible web application after reviewing its current registration.</summary>
    internal Task DesignateAsync() => ChangeAsync(First, []);

    /// <summary>Submit a fresh preview and its exact confirmation using the real native administrator credential.</summary>
    private async Task ChangeAsync(string mode, string[] subjects)
    {
        var confirm = await PreviewAsync(mode, subjects);
        using var saved = await confirm();
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
    }

    /// <summary>Keep the original ETag and review for a controlled race or a deliberately stale submission.</summary>
    internal async Task<Func<Task<HttpResponseMessage>>> PreviewAsync(string mode, string[] subjects)
    {
        var path = Endpoint + Uri.EscapeDataString(test.Id) + Suffix;
        using var read = await test.Http.CatalogueAsync(HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var version = read.Headers.ETag!.ToString();
        var prior = (await read.Content.ReadFromJsonAsync<ConsentReview>(Token))!;
        var input = new ConsentChange(mode, subjects, prior.PolicyVersion, Reason, mode == First, false, string.Empty);
        using var preview = await test.Http.CatalogueAsync(HttpMethod.Post, path, JsonSerializer.Serialize(input, JsonSerializerOptions.Web), version);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        var result = (await preview.Content.ReadFromJsonAsync<ConsentReview>(Token))!;
        var confirmation = input with
        {
            Review = result.Review,
            Confirmed = true
        };
        var body = JsonSerializer.Serialize(confirmation, JsonSerializerOptions.Web);
        return () => test.Http.CatalogueAsync(HttpMethod.Put, path, body, version);
    }

    /// <summary>Recover the current policy through an independent authenticated read after an interrupted operation.</summary>
    internal async Task<ConsentReview> ReadAsync()
    {
        using var response = await test.Http.CatalogueAsync(HttpMethod.Get, Endpoint + Uri.EscapeDataString(test.Id) + Suffix);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ConsentReview>(Token))!;
    }

    /// <summary>Require MFA, an inert continuation, a distinct use audit and real signed tokens with the usual opaque subject.</summary>
    private async Task<string> AutomaticAsync(string expected) =>
        await ManagedRememberedTests.ExchangeAsync(test, await ApprovedAsync(expected));

    /// <summary>Verify authorization before resuming the request or issuing any credentials.</summary>
    internal async Task<ManagedTokenFlow> ApprovedAsync(string expected = FirstAudit)
    {
        var flow = await BeginAsync(null);
        using var response = await flow.CompleteFactorsAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync(Token);
        Assert.True(html.Contains(Continue, StringComparison.Ordinal) && html.Contains(Approved, StringComparison.Ordinal));
        Assert.False(html.Contains(Remember, StringComparison.Ordinal));
        await RequireAuditAsync(flow, expected, ManagedLoginState.Approved);
        return flow;
    }

    /// <summary>Fresh proof for a different or suspended subject ends locally without a reusable decision or credential.</summary>
    private async Task UnmatchedAsync(string? prompt)
    {
        var flow = await BeginAsync(prompt);
        using var response = await flow.CompleteFactorsAsync();
        await ManagedHumanHttp.EntryAsync(response);
        await ManagedHumanHttp.TerminalAsync(test, response.Headers.Location!);
        await RequireAuditAsync(flow, Refused, ManagedLoginState.Denied);
    }

    /// <summary>Use an actual unused authenticator window for each new password and MFA pair.</summary>
    private async Task<ManagedTokenFlow> BeginAsync(string? prompt)
    {
        var journey = test.Http.Environment.Issuer.Account.Journey;
        var accepted = await IssuerContinuationProviderFixture.AcceptedCodesAsync(journey);
        await FactorOracle.PrepareUnusedCodeAsync(journey.Seed, accepted.ToHashSet(StringComparer.Ordinal), Token);
        var flow = new ManagedTokenFlow(test);
        await flow.CacheAsync(prompt);
        return flow;
    }

    /// <summary>Check suspension independently of native revocation, security stamps and the registration revision.</summary>
    internal async Task SuspendAsync()
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Token);
        Assert.Equal(1, await db.Set<AdministratorGovernance>().ExecuteUpdateAsync(set => set.SetProperty(row => row.Revision, row => row.Revision + 1), Token));
        await ConsentSuspension.RevokeAsync(db, Subject, Token);
        await transaction.CommitAsync(Token);
    }

    /// <summary>The audit and interaction must agree, without a stored user consent link or premature code.</summary>
    private async Task RequireAuditAsync(ManagedTokenFlow flow, string expected, ManagedLoginState state)
    {
        await using var scope = test.Http.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var row = await db.Set<ManagedLoginInteraction>().SingleAsync(value => value.RequestId == flow.RequestId, Token);
        Assert.Equal(state, row.State);
        Assert.Null(row.ConsentAuthorizationId);
        Assert.Null(row.CodeId);
        Assert.NotNull(row.MfaVerifiedAt);
        var audit = await db.Set<SecurityAuditIntent>().SingleAsync(value => value.CorrelationId == row.CorrelationId && value.Event == expected, Token);
        Assert.Equal(Subject, audit.ActorId);
        Assert.Equal(test.Id, audit.TargetId);
    }
}
