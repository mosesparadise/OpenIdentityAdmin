using System.Diagnostics;
using System.Net;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.ManagedApplications;
using IdentityPlatform.Core.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Applications;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using OpenIddict.Abstractions;
using OpenIddict.EntityFrameworkCore.Models;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Observe authenticated online authority separately from the lifetime of offline-verifiable signatures.</summary>
internal sealed class CapacityWithdrawal(ManagedCacheTestContext target, ManagedCacheTestContext control,
    IntrospectionEvidence resource, CapacityCommit commits, HttpClient primary, HttpClient peer)
{
    private const string Target = "capacity-withdrawal", Assignment = """{"scopes":["orders.read"]}""";
    private const string Result = "CAPACITY_WITHDRAWAL ";
    private const int Assigned = 2;
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);

    /// <summary>Provision a second machine against the same API resource. No registration or key is replaced during a probe.</summary>
    internal static async Task CheckAsync(CapacityMachine machine, CapacityCatalogue catalogue, CapacityCommit commits,
        HttpClient primary, HttpClient peer, ITestOutputHelper output, CancellationToken token)
    {
        var http = machine.Context.Http;
        var target = await CapacityMachine.RegisterAsync(http, Target, token);
        using var assigned = await http.CatalogueAsync(HttpMethod.Put, ApplicationScopeHttpTests.Path(target.Id), Assignment,
            ApplicationVersion.Create(target.Id, 1), direct: false, csrf: await http.TokenAsync());
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        var resource = await IntrospectionEvidence.CreateAsync(target);
        var probe = new CapacityWithdrawal(target, machine.Context, resource, commits, primary, peer);
        await probe.ObserveAsync(catalogue, output, token);
    }

    /// <summary>Prove selective revocation before disabling the sibling's entire registration under background reads.</summary>
    private async Task ObserveAsync(CapacityCatalogue catalogue, ITestOutputHelper output, CancellationToken token)
    {
        var first = await IssueAsync(target, token);
        var sibling = await IssueAsync(target, token);
        var other = await IssueAsync(control, token);
        Assert.True(first != sibling && first != other && sibling != other);
        await ObserveBothAsync(first, sibling, other, true, true);
        var revoke = TimeSpan.Zero;
        var disable = TimeSpan.Zero;
        var reads = await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            using var response = await RevocationEvidence.SendAsync(primary, Target, first, target.Secret);
            await RevocationEvidence.EmptyAsync(response);
            var start = commits.Take(target.Id, CapacityCommit.Revocation);
            await ObserveBothAsync(first, sibling, other, false, true);
            revoke = Stopwatch.GetElapsedTime(start);
            Assert.True(revoke <= Bound);
            await RequireStateAsync(first, sibling, true, token);
        }, token);
        reads += await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            await ManagedLifecycleJourneyTests.TransitionAsync(target, enabled: false, revision: Assigned);
            var start = commits.Take(target.Id, CapacityCommit.Disable);
            await ObserveBothAsync(first, sibling, other, false, false);
            disable = Stopwatch.GetElapsedTime(start);
            Assert.True(disable <= Bound);
            await RequireStateAsync(first, sibling, false, token);
        }, token);
        output.WriteLine(Result + JsonSerializer.Serialize(new
        {
            revokeTicks = revoke.Ticks,
            disableTicks = disable.Ticks,
            reads
        }));
    }

    /// <summary>Obtain distinct credentials through actual native issuance. Keep the raw values only for introspection and revocation.</summary>
    private async Task<string> IssueAsync(ManagedCacheTestContext client, CancellationToken token)
    {
        using var response = await MachineClientProtocol.TokenAsync(primary, client.ClientIdentifier, ManagedConsentTest.ApiScope, client.Secret, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        return body.RootElement.GetProperty(OpenIddictConstants.Parameters.AccessToken).GetString()!;
    }

    /// <summary>Issue all six authenticated requests concurrently and require remaining signed lifetime after the last response.</summary>
    private async Task ObserveBothAsync(string first, string sibling, string other, bool active, bool siblingActive)
    {
        await Task.WhenAll(ObserveHostAsync(primary, first, sibling, other, active, siblingActive),
            ObserveHostAsync(peer, first, sibling, other, active, siblingActive));
        foreach (var value in new[] { first, sibling, other })
        {
            Assert.True(new JsonWebToken(value).ValidTo > DateTime.UtcNow + Bound);
        }
    }

    /// <summary>Require the exact active or inactive projection for the same tokens on each issuer.</summary>
    private Task ObserveHostAsync(HttpClient issuer, string first, string sibling, string other, bool active, bool siblingActive) =>
        Task.WhenAll(
            active ? resource.ActiveAsync(first, MachineClientRules.Subject(target.Id), issuer) : resource.InactiveAsync(first, issuer),
            siblingActive ? resource.ActiveAsync(sibling, MachineClientRules.Subject(target.Id), issuer) : resource.InactiveAsync(sibling, issuer),
            resource.ActiveAsync(other, MachineClientRules.Subject(control.Id), issuer, control.ClientIdentifier));

    /// <summary>Check the affected native IDs and committed events separately so a successful revocation no-op cannot pass.</summary>
    private async Task RequireStateAsync(string first, string sibling, bool enabled, CancellationToken token)
    {
        await using var scope = target.Http.Environment.Issuer.Account.Journey.Lease.Runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = target.Id;
        var rows = db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Application!.Id == id);
        var revoked = new JsonWebToken(first).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
        var retained = new JsonWebToken(sibling).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
        Assert.True(await rows.AnyAsync(row => row.Id == revoked && row.Status == OpenIddictConstants.Statuses.Revoked, token));
        Assert.True(await rows.AnyAsync(row => row.Id == retained && row.Status == OpenIddictConstants.Statuses.Valid, token));
        Assert.True(await db.Set<ApplicationPolicy>().AnyAsync(row => row.ApplicationId == id && row.Enabled == enabled, token));
        var audits = db.Set<SecurityAuditIntent>().Where(row => row.TargetId == id);
        Assert.Equal(1, await audits.CountAsync(row => row.Event == CapacityCommit.Revocation, token));
        Assert.Equal(enabled ? 0 : 1, await audits.CountAsync(row => row.Event == CapacityCommit.Disable, token));
    }
}
