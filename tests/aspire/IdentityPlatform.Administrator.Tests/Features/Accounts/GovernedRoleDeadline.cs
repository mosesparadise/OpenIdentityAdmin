using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.EntityFrameworkCore.Models;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.GovernedRoleWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Expires the original native access token during one real failed-credential audit and checks the atomic rollback.</summary>
internal sealed class GovernedRoleDeadline : SaveChangesInterceptor
{
    private const int RemainingSeconds = 10;
    private const string Removed = "AdministratorGrantRemoved", Denied = "Denied";
    private const string RejectedPassword = "synthetic-invalid-issuer-password", FormCode = "123456";
    private Action? reachDeadline;

    /// <summary>Admits through the real management route with a shorter native token lifetime and a still-live human issuer session.</summary>
    internal async Task RequireRollbackAsync(ApplicationHttpFixture test)
    {
        var account = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        var tag = await ReadAsync(test, role, true, true);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        var native = db.Set<OpenIddictEntityFrameworkCoreToken>().Where(row => row.Id == test.AccessEntryId);
        var original = await native.Select(row => row.ExpirationDate).SingleAsync(token);
        var expiry = DateTimeOffset.FromUnixTimeSeconds(test.Now.ToUnixTimeSeconds() + RemainingSeconds);
        Assert.True(original > expiry.UtcDateTime);
        Assert.Equal(1, await native.ExecuteUpdateAsync(update => update.SetProperty(row => row.ExpirationDate, expiry.UtcDateTime), token));
        try
        {
            var handle = await PrepareAsync(test, role, false, tag, direct: true);
            var stored = db.Set<RolePermissionIntent>().Where(row => row.Handle == handle);
            Assert.Equal(expiry.ToUnixTimeSeconds(), await stored.Select(row => row.ExpiresAt).SingleAsync(token));
            var form = await FormAsync(test, handle);
            var before = await StateAsync(db, account.ActorId, role, token);
            reachDeadline = () => account.Journey.Clock.Now = expiry;
            await SubmitRejectedAsync(test, form);
            Assert.Null(reachDeadline);
            Assert.Equal(before, await StateAsync(db, account.ActorId, role, token));
            Assert.Equal(1, await stored.CountAsync(token));
        }
        finally
        {
            reachDeadline = null;
            await native.ExecuteUpdateAsync(update => update.SetProperty(row => row.ExpirationDate, original), token);
        }
    }

    /// <summary>Moves the shared manual clock only after the real governance writer stages a denial audit for this command.</summary>
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (reachDeadline is not null && eventData.Context!.ChangeTracker.Entries<SecurityAuditIntent>()
            .Any(row => row.State == EntityState.Added && row.Entity.Event == Removed && row.Entity.Outcome == Denied))
        {
            reachDeadline();
            reachDeadline = null;
        }
        return ValueTask.FromResult(result);
    }

    /// <summary>Submits an incorrect synthetic password only to the same-origin issuer form.</summary>
    private static async Task SubmitRejectedAsync(ApplicationHttpFixture test, Dictionary<string, string> form)
    {
        form[GovernedRoleWire.Action] = Confirm;
        form[Password] = RejectedPassword;
        form[Code] = FormCode;
        using var response = await BrowserIssuerHttp.PostAsync(test.IssuerClient, ConfirmPath, form);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>Independently observes both native and product failure budgets, the target grant, governance revision and denial audits.</summary>
    private static async Task<(int, int, long?, long, int, int)> StateAsync(PlatformDbContext db, string actor, string role, CancellationToken token)
    {
        var budget = await db.Set<AdministratorAuthentication>().Where(row => row.UserId == actor)
            .Select(row => new { row.Failures, row.LockoutUntil }).SingleAsync(token);
        return (await db.Users.Where(row => row.Id == actor).Select(row => row.AccessFailedCount).SingleAsync(token),
            budget.Failures, budget.LockoutUntil, await db.Set<AdministratorGovernance>().Select(row => row.AuthorityRevision).SingleAsync(token),
            await db.RoleClaims.CountAsync(row => row.RoleId == role && row.ClaimType == GrantCases.ClaimType && row.ClaimValue == Grant, token),
            await db.Set<SecurityAuditIntent>().CountAsync(row => row.TargetId == role && row.Event == Removed && row.Outcome == Denied, token));
    }
}
