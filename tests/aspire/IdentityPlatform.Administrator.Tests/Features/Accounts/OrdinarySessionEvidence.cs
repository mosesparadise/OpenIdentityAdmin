using System.Diagnostics;
using System.Net;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Checks committed rows independently of the issuer that admitted or signed out a synthetic ordinary password holder.</summary>
internal static class OrdinarySessionEvidence
{
    private const string Started = "OrdinarySessionStarted", Ended = "OrdinarySessionEnded";
    private const string User = "User", MissingOwner = "Could not create the synthetic ordinary account.";
    private const string SlowDenial = "Committed disablement exceeded the issuer enforcement bound.";
    private const int TemporaryLockMinutes = 5;
    private static readonly TimeSpan EnforcementBound = TimeSpan.FromSeconds(5);

    /// <summary>Uses the actual native manager to create an independent ordinary credential outside pilot and administrator bootstrap.</summary>
    internal static async Task<string> SeedAsync(BrowserHttpsFixture issuer, string name, string password, string? email = null)
    {
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<PlatformUser>>();
        var user = new PlatformUser { UserName = name, Email = email, LockoutEnabled = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded, MissingOwner);
        return user.Id;
    }

    /// <summary>Reads native Identity lockout accounting through a fresh provider context.</summary>
    internal static async Task RequireFailuresAsync(BrowserHttpsFixture issuer, string id, int expected)
    {
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(expected, await db.Users.Where(user => user.Id == id).Select(user => user.AccessFailedCount).SingleAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A failed logout audit cannot end the session, publish success, or partially change independently committed history.</summary>
    internal static async Task RequireRollbackAsync(BrowserHttpsFixture issuer, OrdinarySessionBrowser browser, AccountEditorAuditFault fault, string id)
    {
        var before = await SnapshotAsync(issuer, id);
        Assert.True(before.Active > 0 && before.Starts > 0);
        var form = await browser.FormAsync(OrdinarySessionBrowser.Logout);
        fault.ArmedEvent = Ended;
        using var failed = await browser.PostAsync(OrdinarySessionBrowser.Logout, form);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        Assert.Equal(before, await SnapshotAsync(issuer, id));
    }

    /// <summary>Checks native revocation and matching successful audit without exposing private session handles or submitted credentials.</summary>
    internal static async Task RequireClosedAsync(BrowserHttpsFixture issuer, string id)
    {
        var state = await SnapshotAsync(issuer, id);
        Assert.Equal(1, state.Active);
        const int sessionsIssued = 3;
        Assert.Equal(sessionsIssued, state.Starts);
        Assert.Equal(1, state.Ends);
    }

    /// <summary>Reads only aggregate session state and sanitized event provenance for this synthetic subject.</summary>
    private static async Task<(int Active, int Starts, int Ends)> SnapshotAsync(BrowserHttpsFixture issuer, string id)
    {
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var events = await db.Set<SecurityAuditIntent>().AsNoTracking().Where(row => row.ActorId == id && (row.Event == Started || row.Event == Ended))
            .Select(row => new { row.Event, row.TargetId, row.TargetType, row.CorrelationId }).ToListAsync(token);
        Assert.All(events, row =>
        {
            Assert.Equal(id, row.TargetId);
            Assert.Equal(User, row.TargetType);
            Assert.NotEqual(Guid.Empty, row.CorrelationId);
        });
        return (await db.Set<LocalIdentitySession>().CountAsync(row => row.UserId == id && !row.Revoked, token),
            events.Count(row => row.Event == Started), events.Count(row => row.Event == Ended));
    }

    /// <summary>Rechecks native temporary lock and current privilege without extending a handle; disablement denies the first read on both replicas.</summary>
    internal static async Task RequireEligibilityAsync(BrowserHttpsFixture issuer, OrdinarySessionBrowser session, Uri origin, Uri peer, string id, string name)
    {
        var token = TestContext.Current.CancellationToken;
        await using var scope = issuer.IssuerServices.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var user = db.Users.Where(row => row.Id == id);
        var until = issuer.Issuer.Account.Journey.Clock.Now.AddMinutes(TemporaryLockMinutes);
        using var locked = session.Snapshot(origin);
        await user.ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, until), token);
        await locked.RequireUnavailableAsync();
        await user.ExecuteUpdateAsync(update => update.SetProperty(row => row.LockoutEnd, (DateTimeOffset?)null), token);
        await session.RequireHomeAsync(name);
        using var elevated = session.Snapshot(peer);
        await user.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, true), token);
        await elevated.RequireUnavailableAsync();
        await user.ExecuteUpdateAsync(update => update.SetProperty(row => row.TwoFactorEnabled, false), token);
        await session.RequireHomeAsync(name);
        using var local = session.Snapshot(origin);
        using var remote = session.Snapshot(peer);
        await user.ExecuteUpdateAsync(update => update.SetProperty(row => row.IsEnabled, false), token);
        var elapsed = Stopwatch.StartNew();
        await Task.WhenAll(local.RequireUnavailableAsync(), remote.RequireUnavailableAsync()).WaitAsync(EnforcementBound, token);
        Assert.True(elapsed.Elapsed <= EnforcementBound, SlowDenial);
    }
}
