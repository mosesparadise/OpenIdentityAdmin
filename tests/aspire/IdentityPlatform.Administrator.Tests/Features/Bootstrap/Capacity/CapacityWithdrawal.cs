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
    private const string Issued = "machine-token-issued", Cookie = "Set-Cookie";
    private const int Assigned = 2, TargetTokens = 2;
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
        var first = await IssueAsync(primary, target, token);
        var sibling = await IssueAsync(peer, target, token);
        var other = await IssueAsync(primary, control, token);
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
        }, token);
        await ObserveBothAsync(first, sibling, other, false, true);
        await RequireStateAsync(first, sibling, other, true, token);
        reads += await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            await ManagedLifecycleJourneyTests.TransitionAsync(target, enabled: false, revision: Assigned);
            var start = commits.Take(target.Id, CapacityCommit.Disable);
            await Task.WhenAll(ObserveBothAsync(first, sibling, other, false, false),
                RequireDisabledAsync(primary, token), RequireDisabledAsync(peer, token));
            disable = Stopwatch.GetElapsedTime(start);
            Assert.True(disable <= Bound);
        }, token);
        await ObserveBothAsync(first, sibling, other, false, false);
        await RequireControlAsync(other, token);
        await RequireStateAsync(first, sibling, other, false, token);
        output.WriteLine(Result + JsonSerializer.Serialize(new
        {
            revokeTicks = revoke.Ticks,
            disableTicks = disable.Ticks,
            reads
        }));
    }

    /// <summary>Exclude a blanket exchange outage by issuing fresh control tokens and checking each on the opposite peer.</summary>
    private async Task RequireControlAsync(string previous, CancellationToken token)
    {
        var direct = await IssueAsync(primary, control, token);
        var second = await IssueAsync(peer, control, token);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in new[] { previous, direct, second })
        {
            var id = new JsonWebToken(value).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
            Assert.True(!string.IsNullOrEmpty(id) && ids.Add(id));
        }
        var subject = MachineClientRules.Subject(control.Id);
        await Task.WhenAll(resource.ActiveAsync(direct, subject, peer, control.ClientIdentifier),
            resource.ActiveAsync(second, subject, primary, control.ClientIdentifier));
    }

    /// <summary>Require a genuine client denial on each previously successful issuer with no credentials or redirect.</summary>
    private async Task RequireDisabledAsync(HttpClient issuer, CancellationToken token)
    {
        using var denied = await MachineClientProtocol.TokenAsync(issuer, Target, ManagedConsentTest.ApiScope, target.Secret, token);
        await MachineClientProtocol.RequireErrorAsync(denied, HttpStatusCode.Unauthorized, OpenIddictConstants.Errors.InvalidClient);
        Assert.True(denied.Headers.CacheControl?.NoStore);
        Assert.Null(denied.Headers.Location);
        Assert.False(denied.Headers.Contains(Cookie));
        using var body = JsonDocument.Parse(await denied.Content.ReadAsByteArrayAsync(token));
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.RefreshToken, out _));
        Assert.False(body.RootElement.TryGetProperty(OpenIddictConstants.Parameters.IdToken, out _));
    }

    /// <summary>Obtain distinct credentials through actual native issuance. Keep the raw values only for introspection and revocation.</summary>
    private static async Task<string> IssueAsync(HttpClient issuer, ManagedCacheTestContext client, CancellationToken token)
    {
        using var response = await MachineClientProtocol.TokenAsync(issuer, client.ClientIdentifier, ManagedConsentTest.ApiScope, client.Secret, token);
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
    private async Task RequireStateAsync(string first, string sibling, string other, bool enabled, CancellationToken token)
    {
        await using var scope = target.Http.Environment.Issuer.Account.Journey.Lease.Runtime.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var id = target.Id;
        var rows = db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Application!.Id == id);
        Assert.Equal(TargetTokens, await rows.CountAsync(token));
        var unaffected = new JsonWebToken(other).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
        Assert.True(await db.Set<OpenIddictEntityFrameworkCoreToken>().AnyAsync(row => row.Application!.Id == control.Id &&
            row.Id == unaffected && row.Status == OpenIddictConstants.Statuses.Valid, token));
        var revoked = new JsonWebToken(first).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
        var retained = new JsonWebToken(sibling).GetClaim(OpenIddictConstants.Claims.Private.TokenId).Value;
        Assert.True(await rows.AnyAsync(row => row.Id == revoked && row.Status == OpenIddictConstants.Statuses.Revoked, token));
        Assert.True(await rows.AnyAsync(row => row.Id == retained && row.Status == OpenIddictConstants.Statuses.Valid, token));
        Assert.True(await db.Set<ApplicationPolicy>().AnyAsync(row => row.ApplicationId == id && row.Enabled == enabled, token));
        var audits = db.Set<SecurityAuditIntent>().Where(row => row.TargetId == id);
        Assert.Equal(TargetTokens, await audits.CountAsync(row => row.Event == Issued, token));
        Assert.Equal(1, await audits.CountAsync(row => row.Event == CapacityCommit.Revocation, token));
        Assert.Equal(enabled ? 0 : 1, await audits.CountAsync(row => row.Event == CapacityCommit.Disable, token));
    }
}
