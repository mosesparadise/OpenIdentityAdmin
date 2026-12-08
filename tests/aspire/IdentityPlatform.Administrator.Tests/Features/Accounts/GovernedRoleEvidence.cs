using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Governance;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.GovernedRoleWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Confirms one immutable role command at the issuer and observes real native authorization and the exact committed audit.</summary>
internal static class GovernedRoleEvidence
{
    internal const string Removed = "AdministratorGrantRemoved", Added = "AdministratorGrantAdded", Accepted = "Accepted", Role = "Role", User = "User";

    /// <summary>Removes and restores an Auditor grant using a different authenticated member's actual directory requests as an oracle.</summary>
    internal static async Task RequireChangesAsync(ApplicationHttpFixture test)
    {
        var account = test.Environment.Issuer.Account;
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        using var member = await SpecialistMember.CreateAsync(test);
        var revision = await RevisionAsync(test);
        await member.RequireDirectoryAsync(HttpStatusCode.OK);
        var original = await ReadAsync(test, role, direct: false, present: true);
        Assert.Equal(original, await ReadAsync(test, role, direct: true, present: true));
        var handle = await PrepareAsync(test, role, add: false, original, direct: true);
        Assert.True(handle == await PrepareAsync(test, role, add: false, original, direct: true));
        await member.RequireDirectoryAsync(HttpStatusCode.OK);
        var usedCode = await CommitOnceAsync(test, handle);
        await member.RequireDirectoryAsync(HttpStatusCode.Forbidden);
        var removed = await ReadAsync(test, role, direct: true, present: false);
        Assert.NotEqual(original, removed);
        await RequireStateAsync(test, role, revision + 1, present: false, [Removed]);
        await member.OverlapAsync(test, present: true);
        await member.RequireDirectoryAsync(HttpStatusCode.OK);
        await member.OverlapAsync(test, present: false);
        await member.RequireDirectoryAsync(HttpStatusCode.Forbidden);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, true, true, original), HttpStatusCode.PreconditionFailed);
        const int BothChanges = 2;
        var restore = await PrepareAsync(test, role, add: true, removed, direct: false);
        var form = await FormAsync(test, restore);
        using var denied = await SubmitAsync(test, form, usedCode);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        await RequireStateAsync(test, role, revision + 1, present: false, [Removed]);
        var reviewed = await ReadAsync(test, role, false, false);
        form = await FormAsync(test, await PrepareAsync(test, role, true, reviewed, direct: false));
        using var accepted = await SubmitAsync(test, form, await IssuerContinuationProviderFixture.PrepareStableCodeAsync(account.Journey));
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        await member.RequireDirectoryAsync(HttpStatusCode.OK);
        var restored = await ReadAsync(test, role, direct: false, present: true);
        Assert.NotEqual(original, restored);
        Assert.NotEqual(removed, restored);
        await RequireStateAsync(test, role, revision + BothChanges, present: true, [Removed, Added]);
    }

    /// <summary>Submits the same reviewed intent from two issuer pages with the same native factor, checking for a single accepted command.</summary>
    private static async Task<string> CommitOnceAsync(ApplicationHttpFixture test, string handle)
    {
        var first = await FormAsync(test, handle);
        var second = await FormAsync(test, handle);
        var code = await IssuerContinuationProviderFixture.UnusedCodeAsync(test.Environment.Issuer.Account.Journey);
        var results = await Task.WhenAll(SubmitAsync(test, first, code), SubmitAsync(test, second, code));
        using var a = results[0];
        using var b = results[1];
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.OK);
        Assert.Single(results, result => result.StatusCode == HttpStatusCode.Forbidden);
        using var replay = await SubmitAsync(test, first, code);
        Assert.Equal(HttpStatusCode.Forbidden, replay.StatusCode);
        return code;
    }

    /// <summary>Reads the semantic authority revision independently of the native write-lock revision.</summary>
    internal static async Task<long> RevisionAsync(ApplicationHttpFixture test)
    {
        await using var scope = test.Scope();
        return await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Set<AdministratorGovernance>()
            .Select(row => row.AuthorityRevision).SingleAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>Uses a fresh context to compare grants, revision, number of accepted audits and fixed non-secret actor and target provenance.</summary>
    internal static async Task RequireStateAsync(ApplicationHttpFixture test, string role, long revision, bool present, string[] events)
    {
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var token = TestContext.Current.CancellationToken;
        Assert.Equal(revision, await RevisionAsync(test));
        var claims = await db.RoleClaims.AsNoTracking().Where(row => row.RoleId == role && row.ClaimType == GrantCases.ClaimType && row.ClaimValue == Grant).ToArrayAsync(token);
        Assert.Equal(present ? 1 : 0, claims.Length);
        var audit = await db.Set<SecurityAuditIntent>().Where(row => row.TargetId == role && row.Outcome == Accepted &&
            (row.Event == Removed || row.Event == Added)).AsNoTracking().ToArrayAsync(token);
        Assert.Equal(events.Order(StringComparer.Ordinal), audit.Select(row => row.Event).Order(StringComparer.Ordinal));
        Assert.All(audit, row =>
        {
            Assert.Equal(test.Environment.Issuer.Account.ActorId, row.ActorId);
            Assert.Equal(User, row.ActorType);
            Assert.Equal(Role, row.TargetType);
            Assert.NotEqual(Guid.Empty, row.CorrelationId);
        });
        Assert.Equal(audit.Length, audit.Select(row => row.CorrelationId).Distinct().Count());
        var details = await (from item in db.Set<RolePermissionAuditDetail>()
                             join row in db.Set<SecurityAuditIntent>() on item.AuditId equals row.Id
                             where row.TargetId == role
                             select item).ToArrayAsync(token);
        Assert.Equal(events.Length, details.Length);
        foreach (var row in audit)
        {
            var detail = Assert.Single(details, item => item.AuditId == row.Id);
            Assert.Equal(Grant, detail.Permission);
            Assert.Equal(revision - events.Length + Array.IndexOf(events, row.Event), detail.ReviewedAuthorityRevision);
        }
    }
}
