using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Infrastructure.Features.Identity.ManagedApplications;
using IdentityPlatform.Infrastructure.Persistence;
using IdentityPlatform.Issuer.Tests.Features.Browser;
using IdentityPlatform.Persistence.Tests.Features.ProtocolStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Browser;

/// <summary>Joins actual React creation/editing to the same managed browser ceremony and independent provider/native cryptographic evidence.</summary>
internal static class ApplicationManagedBrowserEvidence
{
    private const int BackchannelSeconds = 12;
    private const int Unauthorized = 401;
    private const int ConsumedInputCount = 2;
    private const int IssuedTokenCount = 4;
    private const int RepeatedJourneys = 2;
    private const string AccessField = "access_token";
    private const string ApplicationsPath = "/applications";

    /// <summary>Creates no alternate registration or HTTP login; one native administrator browser owns the editor and subsequent managed ceremony.</summary>
    internal static async Task<string[]> RunAsync(BootstrapFixture fixture, string provider, bool approve, bool revoke = false,
        Func<IPage, BrowserHttpsFixture, ApplicationEditorRegistration, string, Task>? recovery = null)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock);
        RequireClock(environment, clock);
        await using var browser = await BrowserSession.CreateAsync();
        await using var relyingParty = new ManagedBrowserRelyingParty();
        await relyingParty.StartAsync(environment.Profile.Issuer);
        var page = await browser.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        await using var observation = await ApplicationLifecycleObservation.CreateAsync(page);
        var registration = await ApplicationEditorJourney.RunAsync(page, environment.Profile.ClientUri, environment.Profile.Issuer,
            environment.Issuer.Account.Journey.Clock.Now, WorkspacePresentation.RequireStateAsync, relyingParty.Callback);
        using var transport = CreateTransport();
        var evidence = await BorrowAsync(environment, transport, registration);
        var authority = await ManagedHumanEvidence.AuthorityAsync(evidence);
        var flow = await AuthorizedFlowAsync(page, relyingParty, registration, environment, approve);
        Assert.Equal(authority, await ManagedHumanEvidence.AuthorityAsync(evidence));
        await VerifyAsync(evidence, flow, approve);
        var secrets = approve ? await LifecycleAsync(page, relyingParty, evidence, registration, flow.Secrets, revoke, provider, recovery) : flow.Secrets;
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, ApplicationsPath).AbsoluteUri);
        await BrowserSecretOracle.StorageAsync(page, secrets);
        await observation.RequireAsync(secrets);
        return secrets;
    }

    /// <summary>Redeems the code approved in the browser using the reopened web registration and its relying party's signing key.</summary>
    internal static async Task RunKeyedAsync(BootstrapFixture fixture, string provider)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock);
        RequireClock(environment, clock);
        using var key = new NativeAssertionMaterial();
        string? assertion = null;
        await using var relyingParty = new ManagedBrowserRelyingParty(clientId => assertion = key.Sign(clock.Now.ToUnixTimeSeconds(),
            audience: environment.Profile.Issuer.AbsoluteUri, clientId: clientId));
        await relyingParty.StartAsync(environment.Profile.Issuer);
        await using var browser = await BrowserSession.CreateAsync();
        var page = await browser.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        await using var observation = await ApplicationLifecycleObservation.CreateAsync(page);
        var registration = await ApplicationKeyedWebEditor.RegisterAsync(page, environment, relyingParty.Callback, KeyedApplicationTest.PublicKey(key));
        await ApplicationEditorPublicKey.RequireStoredAsync(environment, registration.Id, key.Policy.Key);
        using var transport = CreateTransport();
        var evidence = await BorrowAsync(environment, transport, registration);
        var authority = await ManagedHumanEvidence.AuthorityAsync(evidence);
        var flow = await AuthorizedFlowAsync(page, relyingParty, registration, environment, approve: true);
        Assert.Equal(authority, await ManagedHumanEvidence.AuthorityAsync(evidence));
        await VerifyAsync(evidence, flow, approve: true);
        Assert.False(string.IsNullOrEmpty(assertion));
        string[] privateValues = [assertion, flow.Verifier, .. flow.Secrets];
        await BrowserSecretOracle.StorageAsync(page, privateValues);
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, ApplicationsPath).AbsoluteUri);
        await BrowserSecretOracle.StorageAsync(page, privateValues);
        await observation.RequireAsync(privateValues);
    }

    /// <summary>Binds the editor-created native app to the user's approved code, public PKCE exchange, issuance audit and unchanged authority.</summary>
    internal static async Task RunNativeAsync(BootstrapFixture fixture, string provider)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock);
        RequireClock(environment, clock);
        await using var browser = await BrowserSession.CreateAsync();
        var page = await browser.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        await using var observation = await ApplicationLifecycleObservation.CreateAsync(page);
        var registration = await ApplicationPublicCodeEditor.RegisterNativeAsync(page, environment.Profile.ClientUri);
        using var transport = CreateTransport();
        var evidence = await BorrowAsync(environment, transport, registration);
        var authority = await ManagedHumanEvidence.AuthorityAsync(evidence);
        var flow = await NativeAppSignIn.RunAsync(environment, page, transport, registration);
        await VerifyAsync(evidence, flow, approve: true);
        Assert.Equal(authority, await ManagedHumanEvidence.AuthorityAsync(evidence));
        await page.GotoAsync(new Uri(environment.Profile.ClientUri, ApplicationsPath).AbsoluteUri);
        string[] privateValues = [flow.Verifier, .. flow.Secrets];
        await BrowserSecretOracle.StorageAsync(page, privateValues);
        await observation.RequireAsync(privateValues);
    }

    /// <summary>Follows a saved public browser registration across a separate user agent, checking its tokens and durable issuance evidence.</summary>
    internal static async Task RunPublicBrowserAsync(BootstrapFixture fixture, string provider)
    {
        var clock = new FactorClock(TimeProvider.System);
        await using var environment = await BrowserHttpsFixture.CreateAsync(fixture, provider, workspace: true, applications: true, managed: true, clock: clock);
        RequireClock(environment, clock);
        await using var host = BrowserClientHost.Create();
        var origin = await PublicBrowserSignIn.StartAsync(host, environment.Profile.Issuer);
        await using var admin = await BrowserSession.CreateAsync();
        var page = await admin.Context.NewPageAsync();
        await ApplicationAccessFixture.SignInAsync(environment, page);
        await using var observation = await ApplicationLifecycleObservation.CreateAsync(page);
        var app = await ApplicationPublicCodeEditor.RegisterBrowserAsync(page, environment.Profile.ClientUri,
            new Uri(origin, PublicBrowserSignIn.Callback).AbsoluteUri, origin.GetLeftPart(UriPartial.Authority));
        using var verifier = CreateTransport();
        var evidence = await BorrowAsync(environment, verifier, app);
        var authority = await ManagedHumanEvidence.AuthorityAsync(evidence);
        await using var consumer = await BrowserSession.CreateAsync();
        var (nonce, tokens) = await PublicBrowserSignIn.RunAsync(environment, await consumer.Context.NewPageAsync(), origin, verifier, app);
        await VerifyInteractionAsync(evidence, nonce, tokens, approve: true);
        Assert.Equal(authority, await ManagedHumanEvidence.AuthorityAsync(evidence));
        string[] privateValues = [tokens.GetProperty(AccessField).GetString()!, tokens.GetProperty(OpenIddictConstants.Parameters.IdToken).GetString()!];
        await BrowserSecretOracle.StorageAsync(page, privateValues);
        await observation.RequireAsync(privateValues);
    }

    /// <summary>Creates an isolated backchannel that never forwards a browser cookie or follows redirects.</summary>
    private static HttpClient CreateTransport() => new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(BackchannelSeconds)
    };

    /// <summary>Completes the relying party's correlated request with fresh password, MFA and the user's explicit decision.</summary>
    private static Task<ManagedBrowserFlow> AuthorizedFlowAsync(IPage page, ManagedBrowserRelyingParty relyingParty,
        ApplicationEditorRegistration registration, BrowserHttpsFixture environment, bool approve) =>
        ManagedBrowserJourney.RunAsync(page, relyingParty, registration, environment.Issuer.Account.Journey.Lease.Username,
            environment.Issuer.Account.Journey.Lease.Password, () => IssuerContinuationProviderFixture.UnusedCodeAsync(environment.Issuer.Account.Journey),
            environment.Issuer.Account.ActorId, approve, PresentationAsync);

    /// <summary>Requires one live clock across enrollment and all three native host roots before any actual browser ceremony begins.</summary>
    private static void RequireClock(BrowserHttpsFixture environment, FactorClock clock)
    {
        Assert.Same(clock, environment.Issuer.Account.Journey.Clock);
        Assert.Same(clock, environment.IssuerServices.GetRequiredService<TimeProvider>());
        Assert.Same(clock, environment.Api!.Services.GetRequiredService<TimeProvider>());
        Assert.Same(clock, environment.Client.Services.GetRequiredService<TimeProvider>());
        Assert.Same(clock, environment.IssuerServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenIddict.Server.OpenIddictServerOptions>>().Value.TimeProvider);
        Assert.Same(clock, environment.Client.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenIddict.Client.OpenIddictClientOptions>>().Value.TimeProvider);
    }

    /// <summary>Disables through React, observes genuine independent issuer denial, then re-enables and completes entirely fresh human/native proof.</summary>
    private static async Task<string[]> LifecycleAsync(IPage page, ManagedBrowserRelyingParty relyingParty, ManagedTokenEvidenceContext evidence,
        ApplicationEditorRegistration registration, string[] priorSecrets, bool revoke, string provider,
        Func<IPage, BrowserHttpsFixture, ApplicationEditorRegistration, string, Task>? recovery)
    {
        var environment = evidence.Environment;
        var prior = Assert.Single((await evidence.SnapshotAsync(applicationOnly: true)).Interactions).RequestId;
        await ApplicationStateJourney.ChangeAsync(page, environment.Profile.ClientUri, registration, enabled: false, WorkspacePresentation.RequireStateAsync);
        await ApplicationStateJourney.RequireDeniedAsync(page, environment.Profile.Issuer, registration);
        if (revoke)
        {
            await (recovery ?? ApplicationGrantBrowserEvidence.RunAsync)(page, environment, registration, provider);
            return priorSecrets;
        }
        await ApplicationStateJourney.ChangeAsync(page, environment.Profile.ClientUri, registration, enabled: true, WorkspacePresentation.RequireStateAsync);
        var flow = await AuthorizedFlowAsync(page, relyingParty, registration, environment, approve: true);
        await VerifyAsync(evidence, flow, approve: true, prior);
        return [.. priorSecrets.Concat(flow.Secrets).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Binds independently persisted ordinal native identity to the actual create-response ID and visible client ID.</summary>
    private static async Task<ManagedTokenEvidenceContext> BorrowAsync(BrowserHttpsFixture environment, HttpClient transport, ApplicationEditorRegistration registration)
    {
        await using var scope = environment.Issuer.Account.CreateScope();
        var application = await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Set<OpenIddictEntityFrameworkCoreApplication>()
            .AsNoTracking().SingleAsync(row => row.Id == registration.Id, TestContext.Current.CancellationToken);
        Assert.True(application.Id == registration.Id && application.ClientId == registration.ClientId);
        return new(environment, transport, registration.Id, registration.ClientId, environment.Issuer.Account.CreateScope);
    }

    /// <summary>Requires exact native interaction, code/token and authority outcomes, then verifies genuine managed credentials cannot call the Admin API.</summary>
    private static async Task VerifyAsync(ManagedTokenEvidenceContext evidence, ManagedBrowserFlow flow, bool approve, string? priorRequest = null)
    {
        Assert.Equal(evidence.Id, flow.Registration.Id);
        await VerifyInteractionAsync(evidence, flow.Nonce, approve ? flow.Body : default, approve, priorRequest);
    }

    /// <summary>Verifies saved interaction ownership, redeemed inputs, issued tokens and the management API boundary.</summary>
    private static async Task VerifyInteractionAsync(ManagedTokenEvidenceContext evidence, string nonce, JsonElement tokens, bool approve, string? priorRequest = null)
    {
        var snapshot = await evidence.SnapshotAsync(applicationOnly: true);
        var journeys = priorRequest is null ? 1 : RepeatedJourneys;
        Assert.Equal(journeys, snapshot.Interactions.Length);
        var interaction = Assert.Single(snapshot.Interactions, row => row.RequestId != priorRequest);
        Assert.True(interaction.ApplicationId == evidence.Id && interaction.UserId == evidence.Environment.Issuer.Account.ActorId &&
            interaction.PasswordVerifiedAt is not null && interaction.MfaVerifiedAt is not null);
        if (!approve)
        {
            Assert.Equal(ManagedLoginState.Denied, interaction.State);
            var request = Assert.Single(snapshot.Tokens);
            Assert.True(request.Id == interaction.RequestId && request.Type == OpenIddictConstants.TokenTypeIdentifiers.Private.RequestToken &&
                request.Status == OpenIddictConstants.Statuses.Valid);
            Assert.Equal(0, snapshot.Authorizations);
            Assert.Null(interaction.CodeId);
            return;
        }
        Assert.Equal(ManagedLoginState.Consumed, interaction.State);
        Assert.NotNull(interaction.ConsentVerifiedAt);
        Assert.Equal(IssuedTokenCount * journeys, snapshot.Tokens.Length);
        Assert.Equal(journeys, snapshot.Authorizations);
        var consumed = snapshot.Tokens.Where(row => row.Id == interaction.RequestId || row.Id == interaction.CodeId).ToArray();
        Assert.Equal(ConsumedInputCount, consumed.Length);
        Assert.All(consumed, row => Assert.True(row.Status == OpenIddictConstants.Statuses.Redeemed));
        await ManagedTokenOracle.ValidateAsync(evidence, nonce, interaction.RequestId!, tokens, interaction.UserId!, applicationOnly: true, multipleFlows: priorRequest is not null);
        await ManagedTokenEvidence.IssuanceAuditAsync(evidence, applicationOnly: true, requestId: interaction.RequestId);
        await ApplicationAccessFixture.RequireAsync(evidence.Environment.Api!.Address, tokens.GetProperty(AccessField).GetString(), Unauthorized);
    }

    /// <summary>Uses existing native Razor theme, keyboard/reflow and sanitized axe checks on password, MFA, consent and cancellation pages.</summary>
    private static async Task PresentationAsync(IPage page)
    {
        await BrowserLoginPresentation.PageAsync(page, dark: false);
        await BrowserLoginPresentation.PageAsync(page, dark: true);
    }
}
