using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Bootstrap;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Testing.Capacity;

namespace IdentityPlatform.Administrator.Tests.Features.ManagedApplications;

/// <summary>Prove that only successful machine publication returns an attempt, with a distinct upper bound on each HTTPS host.</summary>
internal static class ManagedAdmissionEvidence
{
    private const string Invalid = "invalid_client", Wrong = "unused-invalid-credential";
    private const int Primary = 0, Peer = 1, Issued = 4;
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Share issuer identity and authority across two real Kestrel listeners with independent admission windows.</summary>
    internal static async Task RequireAsync(ManagedCacheTestContext test, IssuerAdmissionClock clock, string provider)
    {
        var environment = test.Http.Environment;
        var profile = environment.Profile;
        using var endpoint = new BrowserHttpsEndpoint();
        await using var host = await BrowserIssuerHost.CreateHttpsAsync(environment.Issuer.Account.Journey, provider,
            profile.Registration, profile.ClientUri, endpoint, managed: true);
        using var primary = CapacityMachine.Transport(profile.Issuer);
        using var peer = CapacityMachine.Transport(endpoint.Address);
        peer.DefaultRequestHeaders.Host = profile.Issuer.Authority;
        var machine = await CapacityMachine.CreateAsync(test.Http, primary, peer, Token);
        await RequireChargesAsync(test, clock, machine, primary);
        clock.LeaveAttempts(1);
        await ExchangeAsync(machine, Primary, CapacityOutcome.Success);
        await environment.JoinIssuerAsync();
        await ExchangeAsync(machine, Primary, CapacityOutcome.Success);
        await environment.JoinIssuerAsync();
        await ManagedInteroperabilityTests.ConsumeDiscoveryAsync(primary, environment);
        await ExchangeAsync(machine, Primary, CapacityOutcome.Throttled);
        await ExchangeAsync(machine, Peer, CapacityOutcome.Success);
        clock.LeaveLastTotal();
        await ExchangeAsync(machine, Primary, CapacityOutcome.Success);
        await environment.JoinIssuerAsync();
        await ExchangeAsync(machine, Primary, CapacityOutcome.Throttled);
        await machine.VerifyAsync(Issued, Token);
    }

    /// <summary>A wrong credential and a successful human code exchange must each consume the final attempt.</summary>
    private static async Task RequireChargesAsync(ManagedCacheTestContext test, IssuerAdmissionClock clock, CapacityMachine machine, HttpClient primary)
    {
        var machineClient = machine.Context;
        clock.LeaveAttempts(1);
        using var wrong = await MachineClientProtocol.TokenAsync(primary, machineClient.ClientIdentifier, ManagedConsentTest.ApiScope, Wrong);
        await MachineClientProtocol.RequireErrorAsync(wrong, HttpStatusCode.Unauthorized, Invalid);
        await test.Http.Environment.JoinIssuerAsync();
        await ExchangeAsync(machine, Primary, CapacityOutcome.Throttled);

        clock.Advance();
        var flow = new ManagedTokenFlow(test);
        await flow.ApproveAsync();
        var code = await flow.CodeAsync();
        clock.LeaveAttempts(1);
        using var response = await flow.ExchangeAsync(code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await test.Http.Environment.JoinIssuerAsync();
        await ExchangeAsync(machine, Primary, CapacityOutcome.Throttled);
        await machine.VerifyAsync(0, Token);

        // Discovery for independent signature verification needs a fresh window after the observed denial.
        clock.Advance();
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(Token));
        var row = Assert.Single((await test.SnapshotAsync(applicationOnly: true)).Interactions);
        await ManagedTokenOracle.ValidateAsync(test, flow, body.RootElement, row.UserId!, applicationOnly: true);
    }

    /// <summary>Require a validated signed token or the fixed local 429 response, with no retry or redirection.</summary>
    private static async Task ExchangeAsync(CapacityMachine machine, int node, CapacityOutcome expected)
    {
        var offer = new CapacityOffer(CapacityPhase.Measurement, CapacityStream.Exchange, 0, node, TimeSpan.Zero);
        Assert.Equal(expected, await machine.ExchangeAsync(offer, Token));
    }
}
