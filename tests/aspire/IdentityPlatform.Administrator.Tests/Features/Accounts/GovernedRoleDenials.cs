using System.Net;
using IdentityPlatform.Administrator.Tests.Features.Applications;
using IdentityPlatform.Administrator.Tests.Features.BrowserSessions;
using IdentityPlatform.Administrator.Tests.Features.Governance.Policy;
using IdentityPlatform.Infrastructure.Features.Identity.Persistence;
using IdentityPlatform.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using static IdentityPlatform.Administrator.Tests.Features.Accounts.GovernedRoleWire;

namespace IdentityPlatform.Administrator.Tests.Features.Accounts;

/// <summary>Rejects out-of-policy requests, cross-session confirmation and changes after the original issuer review without committing a role grant.</summary>
internal static class GovernedRoleDenials
{
    private const string PrivateRole = "Reports", Missing = "absent-role", RemoveEvent = "AdministratorGrantRemoved";

    /// <summary>Exercises both grants independently, purpose-bound browser admission, protected roles and expiry of the original source session.</summary>
    internal static async Task RequireAdmissionAsync(ApplicationHttpFixture test)
    {
        var account = test.Environment.Issuer.Account;
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        var tag = await ReadAsync(test, role, true, true);
        var proof = await ProofAsync(test);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, false, false, tag), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, false, false, tag, await AccountEditorWire.ProofAsync(test)), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, false, false, tag, await RoleCreationHttpTests.ProofAsync(test)), HttpStatusCode.BadRequest);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, true, false), HttpStatusCode.PreconditionRequired);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, false, true, tag, proof), HttpStatusCode.Conflict);
        await AccountEditorWire.DeniedAsync(SendAsync(test, role, true, true, tag, permission: Assign), HttpStatusCode.BadRequest);
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var custom = new IdentityRole(PrivateRole) { NormalizedName = PrivateRole.ToUpperInvariant() };
        db.Roles.Add(custom);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        foreach (var id in new[] { custom.Id, Missing, await GrantState.RoleIdAsync(account, GrantCases.Platform) })
        {
            await AccountEditorWire.DeniedAsync(SendAsync(test, id, true), HttpStatusCode.NotFound);
            await AccountEditorWire.DeniedAsync(SendAsync(test, id, false, false, tag, proof), HttpStatusCode.NotFound);
        }
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        await RequireMissingGrantAsync(test, role, tag, proof);
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        await GrantState.RemoveClaimAsync(account, GrantCases.Platform, Change);
        await RequireMissingGrantAsync(test, role, tag, proof);
        await GrantState.AddClaimAsync(account, GrantCases.Platform, GrantCases.ClaimType, Change);
        Assert.Equal(tag, await ReadAsync(test, role, true, true));
    }

    /// <summary>Applies the conjunctive policy to both disclosed review data and attempts to prepare a mutation.</summary>
    private static async Task RequireMissingGrantAsync(ApplicationHttpFixture test, string role, string tag, string proof)
    {
        foreach (var direct in new[] { true, false })
        {
            await AccountEditorWire.DeniedAsync(SendAsync(test, role, direct), HttpStatusCode.Forbidden);
            await AccountEditorWire.DeniedAsync(SendAsync(test, role, direct, false, tag, proof), HttpStatusCode.Forbidden);
        }
    }

    /// <summary>A cancellation invalidates all tabs; withdrawing a required grant and interrupting audit persistence both preserve reviewed state.</summary>
    internal static async Task RequireConfirmationAsync(ApplicationHttpFixture test, AccountEditorAuditFault fault)
    {
        var account = test.Environment.Issuer.Account;
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        var tag = await ReadAsync(test, role, false, true);
        var revision = await GovernedRoleEvidence.RevisionAsync(test);
        var handle = await PrepareAsync(test, role, false, tag, direct: false);
        var pending = await FormAsync(test, handle);
        var cancel = await FormAsync(test, handle, cancel: true);
        using var cancelled = await SubmitAsync(test, cancel, null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var code = await IssuerContinuationProviderFixture.UnusedCodeAsync(account.Journey);
        using var reused = await SubmitAsync(test, pending, code);
        Assert.Equal(HttpStatusCode.Forbidden, reused.StatusCode);
        handle = await PrepareAsync(test, role, false, tag, direct: true);
        pending = await FormAsync(test, handle);
        await GrantState.SetMembershipsAsync(account, GrantCases.Identity);
        using var revoked = await SubmitAsync(test, pending, code);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        await GovernedRoleEvidence.RequireStateAsync(test, role, revision, true, []);
        tag = await RequireStaleRoleAsync(test, role, tag);
        handle = await PrepareAsync(test, role, false, tag, direct: true);
        pending = await FormAsync(test, handle);
        fault.ArmedOutcome = GovernedRoleEvidence.Accepted;
        fault.ArmedEvent = RemoveEvent;
        using var failed = await SubmitAsync(test, pending, await IssuerContinuationProviderFixture.UnusedCodeAsync(account.Journey));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(1, fault.Fired);
        fault.ArmedEvent = null;
        Assert.Equal(tag, await ReadAsync(test, role, true, true));
        await GovernedRoleEvidence.RequireStateAsync(test, role, revision, true, []);
    }

    /// <summary>A native role change after the issuer form was opened invalidates that precise command and its approval.</summary>
    private static async Task<string> RequireStaleRoleAsync(ApplicationHttpFixture test, string role, string original)
    {
        var form = await FormAsync(test, await PrepareAsync(test, role, false, original, direct: true));
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var replacement = Guid.NewGuid().ToString();
        Assert.Equal(1, await db.Roles.Where(row => row.Id == role).ExecuteUpdateAsync(update => update.SetProperty(row => row.ConcurrencyStamp, replacement),
            TestContext.Current.CancellationToken));
        var code = await IssuerContinuationProviderFixture.PrepareStableCodeAsync(test.Environment.Issuer.Account.Journey);
        using var denied = await SubmitAsync(test, form, code);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var changed = await ReadAsync(test, role, true, true);
        Assert.NotEqual(original, changed);
        return changed;
    }

    /// <summary>An authenticator ceremony performed after source-session revocation cannot authorize the prepared command.</summary>
    internal static async Task RequireRevokedSessionAsync(ApplicationHttpFixture test)
    {
        var account = test.Environment.Issuer.Account;
        await GrantState.SetMembershipsAsync(account, GrantCases.Platform);
        var role = await GrantState.RoleIdAsync(account, GrantCases.Auditor);
        var tag = await ReadAsync(test, role, true, true);
        var revision = await GovernedRoleEvidence.RevisionAsync(test);
        var form = await FormAsync(test, await PrepareAsync(test, role, false, tag, direct: true));
        await using var scope = test.Scope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        Assert.Equal(1, await db.Set<AdministratorSession>().Where(row => row.PublicId == test.SourceSession)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Revoked, true), TestContext.Current.CancellationToken));
        using var denied = await SubmitAsync(test, form, await IssuerContinuationProviderFixture.UnusedCodeAsync(account.Journey));
        Assert.Contains(denied.StatusCode, new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden });
        await GovernedRoleEvidence.RequireStateAsync(test, role, revision, true, [RemoveEvent, GovernedRoleEvidence.Added]);
    }
}
