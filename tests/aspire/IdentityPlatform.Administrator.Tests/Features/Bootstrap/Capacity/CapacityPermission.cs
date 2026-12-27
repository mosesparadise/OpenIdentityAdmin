using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IdentityPlatform.Administrator.Tests.Features.Accounts;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Core.Features.Users;
using IdentityPlatform.Infrastructure.Features.Sessions.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Bootstrap;

/// <summary>Withdraw one reviewed Auditor grant while that same member continues to read the application catalogue.</summary>
internal sealed class CapacityPermission(HttpClient member, HttpClient second, HttpClient actor, HttpClient peer)
{
    private const string First = CapacityUsers.Prefix + "1", Path = UserDirectoryData.BrowserCollection + "?search=" + First + "&pageSize=1";
    private const string Marker = "CAPACITY_PERMISSION ", Cookie = "Set-Cookie", Title = "title", Forbidden = "User directory access is forbidden.";
    private static readonly TimeSpan Bound = TimeSpan.FromSeconds(5);

    /// <summary>Keep separate operator and member cookies across the same two HTTPS pairs and require unchanged authority credentials.</summary>
    internal static async Task CheckAsync(ApplicationHttpFixture http, HttpClient peer, CapacityCommit commits,
        ITestOutputHelper output, CancellationToken token)
    {
        var cookies = new CookieContainer();
        using var auditor = await SpecialistMember.CreateAsync(http, sharedCookies: cookies);
        using var second = ApplicationHttpFixture.Client(peer.BaseAddress!, cookies);
        second.DefaultRequestHeaders.Host = http.Environment.Profile.ClientUri.Authority;
        var probe = new CapacityPermission(auditor.Browser, second, http.Browser, peer);
        var journey = http.Environment.Issuer.Account.Journey;
        var catalogue = await CapacityCatalogue.LoadAsync(journey.Lease.Runtime, auditor.Browser, second, token);
        var requests = http.Environment.TokenRequests;
        var session = await SessionAsync(http, auditor, token);
        var expiry = await auditor.AccessExpiryAsync(http);
        await probe.WithdrawAsync(http, commits, catalogue, output, token);
        Assert.True(session == await SessionAsync(http, auditor, token));
        Assert.Equal(requests, http.Environment.TokenRequests);
        Assert.Equal(expiry, await auditor.AccessExpiryAsync(http));
        Assert.True(expiry > http.Now + Bound && http.SignedAccessExpiry > http.Now + Bound);
    }

    /// <summary>Prepare a genuine BFF review and issue exactly one confirmation with an unused native factor at the issuer.</summary>
    private async Task WithdrawAsync(ApplicationHttpFixture http, CapacityCommit commits, CapacityCatalogue catalogue,
        ITestOutputHelper output, CancellationToken token)
    {
        var account = http.Environment.Issuer.Account;
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        var revision = await GovernedRoleEvidence.RevisionAsync(http);
        var tag = await GovernedRoleWire.ReadAsync(http, role, direct: false, present: true);
        var handle = await GovernedRoleWire.PrepareAsync(http, role, add: false, tag, direct: false);
        var form = await GovernedRoleWire.FormAsync(http, handle);
        var code = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(account.Journey);
        await ObserveAsync(true, token);
        var elapsed = TimeSpan.Zero;
        var reads = await CapacityBackground.AroundAsync(catalogue.ReadAsync, async () =>
        {
            using var response = await GovernedRoleWire.SubmitAsync(http, form, code);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var start = commits.Take(role, GovernedRoleEvidence.Removed);
            await ObserveAsync(false, token);
            elapsed = Stopwatch.GetElapsedTime(start);
            Assert.True(elapsed <= Bound);
            await GovernedRoleEvidence.RequireStateAsync(http, role, revision + 1, present: false, [GovernedRoleEvidence.Removed]);
        }, token);
        await ObserveAsync(false, token);
        output.WriteLine(Marker + JsonSerializer.Serialize(new
        {
            permissionTicks = elapsed.Ticks,
            reads
        }));
    }

    /// <summary>Both peers must observe the member’s loss of access while the independent operator still sees the same seeded user.</summary>
    private Task ObserveAsync(bool granted, CancellationToken token) => Task.WhenAll(
        DirectoryAsync(member, granted, token), DirectoryAsync(second, granted, token),
        DirectoryAsync(actor, true, token), DirectoryAsync(peer, true, token));

    /// <summary>Distinguish the precise directory refusal from authentication, transport and dependency failures.</summary>
    private static async Task DirectoryAsync(HttpClient client, bool granted, CancellationToken token)
    {
        using var response = await client.GetAsync(Path, token);
        Assert.False(response.Headers.Contains(Cookie));
        Assert.True(response.Headers.CacheControl?.NoStore);
        if (granted)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var page = await response.Content.ReadFromJsonAsync<UserPage>(token);
            Assert.True(page is { Page: 1, PageSize: 1, HasMore: true } && page.ExpiresAt > DateTimeOffset.UtcNow &&
                page.Items is [{ Id: First, UserName: First, Enabled: false }]);
            return;
        }
        await UserDirectoryHttpTests.RequireProblemAsync(response, HttpStatusCode.Forbidden);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        Assert.True(problem.RootElement.GetProperty(Title).GetString() == Forbidden);
    }

    /// <summary>Compare stable ticket identity without capturing protected content or exporting identifiers.</summary>
    private static async Task<(string, string)> SessionAsync(ApplicationHttpFixture http, SpecialistMember auditor, CancellationToken token)
    {
        await using var scope = http.Environment.Client.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AdminSessionDbContext>();
        var row = await db.Set<AdminSessionTicket>().AsNoTracking()
            .SingleAsync(ticket => ticket.Subject == auditor.Id && ticket.RevokedAt == null, token);
        return (row.Digest, row.SourceSession);
    }
}
