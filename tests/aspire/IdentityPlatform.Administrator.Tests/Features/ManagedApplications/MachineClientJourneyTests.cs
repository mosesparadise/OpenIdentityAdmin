using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.Bootstrap;
using IdentityPlatform.Administrator.Tests.Features.Factors;
using IdentityPlatform.Administrator.Tests.Fixtures;
using IdentityPlatform.Core.Features.Applications;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Verifies real native client authentication and a signed application-only access token after protected API assignment.</summary>
[Collection("administrator-bootstrap")]
public sealed class MachineClientJourneyTests(BootstrapFixture fixture)
{
    private const string Client = "orders-machine-client";
    private const string Display = "Order indexing service";
    private const string Scope = "orders.read";
    private const string InvoiceAudience = "invoices-api";
    private const string ScopeSeparator = " ";
    private const string InvalidRequest = "invalid_request";
    private const string InvalidClient = "invalid_client";
    private const int RotatedRevision = 3;
    private const string InvalidScope = "invalid_scope";
    private const string Access = "access_token";

    // Invoice, original order and separately surrendered order tokens precede the rotation.
    private const int BeforeRotation = 3;
    private const int AfterCredentialProbe = BeforeRotation + 1;
    private const int AfterFreshOrder = AfterCredentialProbe + 1;
    private const int AfterReassignment = AfterFreshOrder + 1;
    private const int AssignedRevision = 2;
    private const int ClearedRevision = 4;
    private const int ReassignedRevision = 5;
    private const string IncorrectCredential = "unused-invalid-secret";
    private const string OpenId = "openid";

    /// <summary>Rejects unassigned scopes and wrong credentials, verifies signed claims, and stops issuance when the registration is disabled.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_ConfidentialMachine_When_ExchangingAssignedScope_Then_OnlyItsApiAcceptsTheServiceIdentity(string provider)
    {
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true);
        var body = JsonSerializer.Serialize(new ApplicationMachineCreate(Client, Display, http.Now.AddDays(1).ToString(ApplicationEditorRules.ExpiryFormat, System.Globalization.CultureInfo.InvariantCulture)), JsonSerializerOptions.Web);
        using var created = await http.CreateAsync(body, machine: true);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var service = await created.Content.ReadFromJsonAsync<ApplicationCredentialOutput>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(service);
        Assert.Equal("managed-machine-v1", service.Application.Profile);
        Assert.Empty(service.Application.RedirectUris);
        var test = new ManagedCacheTestContext(http, service.Application.Id, Client, string.Empty, service.ClientSecret);
        using var denied = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, service.ClientSecret);
        await MachineClientProtocol.RequireErrorAsync(denied, HttpStatusCode.BadRequest, InvalidScope);
        IntrospectionEvidence? registration = null;
        var scopeId = await ManagedConsentTest.SeedAsync(test, machine: true, beforeAssignment: async () =>
        {
            registration = await IntrospectionEvidence.CreateAsync(test);
            await registration.RequireReferenceAsync();
        });
        var probe = registration ?? throw new InvalidOperationException();
        await RequireAudienceSelectionAsync(http, test.Id, service.ClientSecret, probe);
        using var wrong = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, IncorrectCredential);
        await MachineClientProtocol.RequireErrorAsync(wrong, HttpStatusCode.Unauthorized, InvalidClient);
        using var identity = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, OpenId, service.ClientSecret);
        await MachineClientProtocol.RequireErrorAsync(identity, HttpStatusCode.BadRequest, InvalidRequest);
        using var response = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, service.ClientSecret);
        await MachineClientProtocol.RequireAccessAsync(http.IssuerClient, response, service.Application.Id);
        using var machine = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var machineAccess = machine.RootElement.GetProperty(Access).GetString()!;
        await probe.VerifyAsync(machineAccess, MachineClientRules.Subject(test.Id));
        await GovernedRoleSourceEvidence.RequireMachineAsync(http, machineAccess);
        using var deletion = await http.DirectGetAsync(DeletionWire.Path(http.Environment.Issuer.Account.ActorId) + DeletionWire.Review, credential: machineAccess);
        await UserDirectoryHttpTests.RequireProblemAsync(deletion, HttpStatusCode.Unauthorized);
        await RevokeAsync(test, probe, machineAccess);
        await RequireLifecycleAsync(test, scopeId, probe, machineAccess, service);
    }

    /// <summary>Reconcile every issued token and audit independently of whether the caller obtained a response or credit.</summary>
    [Theory, MemberData(nameof(StoreTests.Providers), MemberType = typeof(StoreTests))]
    public async Task Given_LastAttempt_When_MachinePublicationIsInterrupted_Then_OnlyCommittedWorkSurvivesWithoutCredit(string provider)
    {
        const int AfterDisconnect = 1, AfterCancellation = AfterDisconnect + 1, AfterRollover = AfterCancellation + 1;
        var fault = new MachinePublicationFault();
        await using var http = await ApplicationHttpFixture.CreateAsync(fixture, provider, managed: true,
            configureIssuer: fault.Register, clock: new FactorClock(TimeProvider.System));
        var machine = await CapacityMachine.RegisterAsync(http, Client, TestContext.Current.CancellationToken);
        await ManagedConsentTest.SeedAsync(machine, machine: true);
        var history = new MachineRetentionEvidence();
        await fault.RollbackAsync(machine);
        await history.RequireAsync(machine, 0);
        await fault.DisconnectAsync(machine);
        await history.RequireAsync(machine, AfterDisconnect);
        await fault.CancelAsync(machine);
        await history.RequireAsync(machine, AfterCancellation);
        await fault.RolloverAsync(machine);
        await history.RequireAsync(machine, AfterRollover);
    }

    /// <summary>One Basic request revokes exactly one access token and retains other current credentials.</summary>
    private static async Task RevokeAsync(ManagedCacheTestContext test, IntrospectionEvidence probe, string original)
    {
        var client = test.Http.IssuerClient;
        using var response = await MachineClientProtocol.TokenAsync(client, Client, Scope, test.Secret);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var access = body.RootElement.GetProperty(Access).GetString()!;
        await probe.ActiveAsync(access);
        using var revoked = await RevocationEvidence.SendAsync(client, Client, access, test.Secret);
        await RevocationEvidence.EmptyAsync(revoked);
        await probe.InactiveAsync(access);
        await probe.ActiveAsync(original);
        await RevocationEvidence.AuditAsync(test);
    }

    /// <summary>Prove that old tokens stay inactive after restoration of a scope and during registration disablement.</summary>
    private static async Task RequireLifecycleAsync(ManagedCacheTestContext test, string scopeId, IntrospectionEvidence probe, string machineAccess,
        ApplicationCredentialOutput service)
    {
        var http = test.Http;
        var history = new MachineRetentionEvidence();
        await history.RequireAsync(test, BeforeRotation);
        var replacement = await RotateAsync(http, service);
        await history.RequireAsync(test, AfterCredentialProbe);
        await probe.InactiveAsync(machineAccess);
        using var fresh = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, replacement);
        using var payload = JsonDocument.Parse(await fresh.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var access = payload.RootElement.GetProperty(Access).GetString()!;
        await probe.ActiveAsync(access);
        await history.RequireAsync(test, AfterFreshOrder);
        await RequireRetainedScopeAsync(test, scopeId, probe, access);
        await history.RequireAsync(test, AfterFreshOrder);
        await probe.InactiveAsync(access);
        using var final = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, replacement);
        using var content = JsonDocument.Parse(await final.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var latest = content.RootElement.GetProperty(Access).GetString()!;
        await probe.ActiveAsync(latest);
        await history.RequireAsync(test, AfterReassignment);
        await ManagedLifecycleJourneyTests.TransitionAsync(test, enabled: false, revision: ReassignedRevision);
        await probe.InactiveAsync(latest);
        await probe.DisableAsync();
        using var disabled = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, replacement);
        await MachineClientProtocol.RequireErrorAsync(disabled, HttpStatusCode.Unauthorized, InvalidClient);
        await history.RequireAsync(test, AfterReassignment);
    }

    /// <summary>Checks separate signed tokens for distinct audiences and the issuer's refusal of a combined request.</summary>
    private static async Task RequireAudienceSelectionAsync(ApplicationHttpFixture http, string id, string secret, IntrospectionEvidence probe)
    {
        using var invoice = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, ManagedConsentTest.OtherApiScope, secret);
        Assert.Equal(HttpStatusCode.OK, invoice.StatusCode);
        using var invoiceBody = JsonDocument.Parse(await invoice.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        await MachineClientProtocol.VerifyAsync(http.IssuerClient, invoiceBody.RootElement.GetProperty(Access).GetString()!, id, InvoiceAudience, ManagedConsentTest.OtherApiScope);
        await probe.InactiveAsync(invoiceBody.RootElement.GetProperty(Access).GetString()!);
        using var both = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope + ScopeSeparator + ManagedConsentTest.OtherApiScope, secret);
        await MachineClientProtocol.RequireErrorAsync(both, HttpStatusCode.BadRequest, InvalidScope);
    }

    /// <summary>Removes the live application assignment and observes the original issued token's retained scope through the protected API.</summary>
    private static async Task RequireRetainedScopeAsync(ManagedCacheTestContext test, string scopeId, IntrospectionEvidence probe, string access)
    {
        const string Scopes = "/api/v1/scopes/";
        const string Referenced = "referenced";
        using var clear = await test.Http.CatalogueAsync(HttpMethod.Put, ApplicationScopeHttpTests.Path(test.Id), ApplicationScopeHttpTests.Clear,
            ApplicationVersion.Create(test.Id, RotatedRevision), direct: false, csrf: await test.Http.TokenAsync());
        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        await probe.InactiveAsync(access);
        using var response = await test.Http.CatalogueAsync(HttpMethod.Get, Scopes + Uri.EscapeDataString(scopeId));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.True(body.RootElement.GetProperty(Referenced).GetBoolean());
        const string OrdersOnly = """{"scopes":["orders.read"]}""";
        using var assign = await test.Http.CatalogueAsync(HttpMethod.Put, ApplicationScopeHttpTests.Path(test.Id), OrdersOnly,
            ApplicationVersion.Create(test.Id, ClearedRevision), direct: false, csrf: await test.Http.TokenAsync());
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
    }

    /// <summary>Rotates the secret through the BFF and exercises both credentials against the native token endpoint.</summary>
    private static async Task<string> RotateAsync(ApplicationHttpFixture http, ApplicationCredentialOutput original)
    {
        using var response = await http.UpdateAsync(original.Application.Id, ApplicationHttpUpdateEvidence.Replacement(http.Now),
            ApplicationVersion.Create(original.Application.Id, AssignedRevision), replacement: true);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rotated = await response.Content.ReadFromJsonAsync<ApplicationCredentialOutput>(cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotNull(rotated);
        Assert.NotEqual(original.ClientSecret, rotated.ClientSecret);
        using var previous = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, original.ClientSecret);
        await MachineClientProtocol.RequireErrorAsync(previous, HttpStatusCode.Unauthorized, InvalidClient);
        using var current = await MachineClientProtocol.TokenAsync(http.IssuerClient, Client, Scope, rotated.ClientSecret);
        Assert.Equal(HttpStatusCode.OK, current.StatusCode);
        return rotated.ClientSecret;
    }
}
